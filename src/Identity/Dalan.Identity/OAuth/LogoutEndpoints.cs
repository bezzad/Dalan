using Dalan.Admin.Contracts;
using Dalan.Identity.Data;
using Dalan.Identity.Sessions;
using Dalan.Sites.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dalan.Identity.OAuth;

/// <summary>What the logout page posts: the query of /oauth/logout as the app sent it, and the person's answer.</summary>
internal sealed record LogoutRequest(string? Query, string? Answer);

/// <summary>AUTH-64: the question "Log out of Dalan too?": the app (null when unknown) and who is logged in.</summary>
internal sealed record LogoutJson(string? ClientId, string? Url, string Name, string? AppName = null);

internal sealed record LogoutAnswer(LogoutJson Logout);

/// <summary>AUTH-64: nothing to go back to: the page says where the person stands.</summary>
internal sealed record LogoutDone(bool LoggedOut);

/// <summary>
/// AUTH-64: RP-Initiated Logout 1.0. <c>GET /oauth/logout</c> is Dalan's own page; it posts the query here (same Origin, like
/// the consent). Dalan's session ends only on the person's Yes. The way back is followed only when it is a return address of
/// the app (AUTH-40, AUTH-55), with <c>state</c>; a foreign address, a bad hint or another app's hint is an error on Dalan's page.
/// </summary>
internal static class LogoutEndpoints
{
    public static void MapLogout(this IEndpointRouteBuilder endpoints) => endpoints.MapPost("/oauth/logout", LogoutAsync).AddEndpointFilter<OAuthLimitFilter>();

    private static async Task<IResult> LogoutAsync(
        HttpContext http, ISiteDirectory sites, OAuthStore store, OAuthKey key, SigningKeys signing, SessionTokens sessions,
        IAccessLog accessLog, IDbContextFactory<IdentityDb> dbFactory, IConfiguration configuration)
    {
        if (!AuthorizeEndpoints.SameOrigin(http))
            return AuthJson.Error(StatusCodes.Status403Forbidden, "bad_origin", "This call must come from Dalan's own page.");
        if (await AuthJson.ReadAsync<LogoutRequest>(http) is not { Query: { } text } body || body.Answer is not (null or "yes" or "no"))
            return AuthJson.BadRequest("bad_request", "Send {\"query\":\"<the query of /oauth/logout>\",\"answer\":null|\"yes\"|\"no\"}.");

        var query = QueryHelpers.ParseQuery(text);
        var hint = AuthorizeEndpoints.One(query, "id_token_hint");
        var clientId = AuthorizeEndpoints.One(query, "client_id");
        var back = AuthorizeEndpoints.One(query, "post_logout_redirect_uri");
        var state = AuthorizeEndpoints.One(query, "state");

        // The hint is an ID token Dalan made: its signature and issuer; an old one is fine (OpenID Connect RP-Initiated Logout 2).
        string? hintSubject = null;
        if (hint is not null)
        {
            var checkedHint = await new JsonWebTokenHandler().ValidateTokenAsync(hint, new TokenValidationParameters
            {
                ValidIssuer = TokenEndpoints.Issuer(configuration),
                ValidateAudience = false,
                ValidateLifetime = false,
                IssuerSigningKeys = await signing.ValidationKeysAsync(http.RequestAborted),
                ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256],
            });
            var audience = checkedHint.IsValid ? (checkedHint.SecurityToken as JsonWebToken)?.Audiences.SingleOrDefault() : null;
            if (audience is null || (clientId is not null && clientId != audience))
                return AuthJson.BadRequest("invalid_id_token_hint", "id_token_hint is not an ID token Dalan gave to this app.");
            clientId = audience;
            hintSubject = (checkedHint.SecurityToken as JsonWebToken)?.Subject;
        }

        // The way back: only a return address of this app, never a foreign one.
        // AUTH-56: an app by its own row, with its registered logout addresses only (exact; loopback on any port).
        var client = clientId is null ? null : await OAuthApps.LiveAsync(store, sites, clientId, http.RequestAborted);
        if (clientId is not null && client is null)
            return AuthJson.BadRequest("invalid_client", "This app has not turned on Login with Dalan.");
        var site = client is null || client.IsApp ? null : await sites.FindAsync(client.ClientId, http.RequestAborted);
        string? redirect = null;
        if (back is not null)
        {
            var allowed = client is { IsApp: true } ? OAuthApps.Matches(back, client.PostLogoutRedirectUris)
                : site is not null && ReturnAddress.Check(back, [site.Url, .. site.OtherUrls ?? []]).Kind is ReturnKind.Site or ReturnKind.Local;
            if (!allowed)
                return AuthJson.BadRequest("invalid_post_logout_redirect_uri",
                    "post_logout_redirect_uri must be a logout address of this app: its own site, or one registered for it (with client_id or id_token_hint).");
            redirect = state is null ? back : QueryHelpers.AddQueryString(back, "state", state);
        }

        IResult Leave(bool loggedOut) => redirect is null ? AuthJson.Ok(new LogoutDone(loggedOut)) : AuthJson.Ok(new RedirectAnswer(redirect));

        if (!(http.User.Identity?.IsAuthenticated ?? false)) return Leave(true);
        var userId = SessionTokens.UserId(http.User);
        // A hint of another person (or of another account on this browser) never ends this session.
        if (hintSubject is not null && hintSubject != key.Subject(clientId!, userId)) return Leave(false);

        switch (body.Answer)
        {
            case null:
                await using (var db = await dbFactory.CreateDbContextAsync(http.RequestAborted))
                {
                    var name = await db.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).FirstOrDefaultAsync(http.RequestAborted);
                    var url = client is { IsApp: true, RedirectUris: [var first, ..] } ? OAuthApps.Origin(first) : site?.Url;
                    return AuthJson.Ok(new LogoutAnswer(new LogoutJson(clientId, url, name ?? "", client is { IsApp: true } ? client.Name : null)));
                }
            case "yes":
                await accessLog.RecordAsync(AccessActor.User, userId, http.Connection.RemoteIpAddress, http.Connection.RemotePort,
                    http.RequestAborted);
                await sessions.SignOutAsync(http);
                return Leave(true);
            default:
                return Leave(false);
        }
    }
}
