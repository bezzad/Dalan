using System.Buffers.Text;
using System.Text.Json;
using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Identity.Sessions;
using Dalan.Notification.Contracts;
using Dalan.Sites.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.OAuth;

internal sealed record TurnOnRequest(string? Site);

/// <summary>
/// AUTH-40: a client in the builder's list. The secret is never here. AUTH-57, AUTH-58: its account policy, method policy and
/// max_auth_age (null: the server's value).
/// </summary>
internal record ClientJson(
    string ClientId, DateTimeOffset CreatedAt, string AccountPolicy, string MethodPolicy, int? MaxAuthAge, bool PhoneAllowed,
    string IdTokenAlg)
{
    public ClientJson(ClientRow row) : this(row.ClientId, row.CreatedAt, row.AccountPolicy, row.MethodPolicy, row.MaxAuthAge, row.PhoneAllowed,
        row.IdTokenAlg) { }

    public ClientJson(ClientRow row, SiteLoginInfo site) : this(row) => ReturnOrigins = [site.Url, .. site.OtherUrls ?? []];

    public string[] ReturnOrigins { get; } = [];
}

/// <summary>AUTH-61: whether the client may ask for the phone (scope <c>phone</c>; the user still ticks it).</summary>
internal sealed record PhoneRequest(bool? PhoneAllowed);

/// <summary>AUTH-58: the new method policy of a client and, optionally, how old its email or SMS proof may be (seconds).</summary>
internal sealed record MethodPolicyRequest(string? MethodPolicy, int? MaxAuthAge);

/// <summary>AUTH-57: the new account policy of a client, one of the five names.</summary>
internal sealed record AccountPolicyRequest(string? AccountPolicy);

/// <summary>CLI-190: one Save, including the explicit choice to use the server's age (null). AUTH-73: the ID token algorithm,
/// unchanged when left out.</summary>
internal sealed record RulesRequest(string? AccountPolicy, string? MethodPolicy,
    [property: System.Text.Json.Serialization.JsonRequired] int? MaxAuthAge, bool? PhoneAllowed, string? IdTokenAlg = null);

/// <summary>AUTH-40: the answer that carries the secret, once.</summary>
internal sealed record SecretJson : ClientJson
{
    public SecretJson(ClientRow row, SiteLoginInfo site, string secret) : base(row, site) => Secret = secret;

    public string Secret { get; }
}

/// <summary>AUTH-67: which login methods this server can do now, so the dashboard explains a choice before a save.</summary>
internal sealed record MethodsJson(bool Sms, bool Email);

/// <summary>AUTH-40, AUTH-67: the owner's clients, the methods this server can do and its default proof age (seconds).</summary>
internal sealed record ClientsJson(IEnumerable<ClientJson> Clients, MethodsJson Methods, int FreshProofSeconds, string[] Scopes);

/// <summary>AUTH-43: a site the user allowed. <see cref="Url"/> is null when the site is gone.</summary>
internal sealed record AllowedSiteJson(
    string ClientId, string? Url, string[] Scopes, bool Email, DateTimeOffset CreatedAt, bool Phone, string? Name = null);

internal sealed record AllowedSitesJson(IEnumerable<AllowedSiteJson> Sites);

/// <summary>
/// AUTH-40: the owner of a site (SITE-16, asked of Sites at each call) turns its client on and off and gets a new secret.
/// A session or an access key may call (like the other builder doors). AUTH-43: a user's own list of allowed sites
/// (session only). Every call writes the access log (ADM-01); every change of a client the audit log (ADM-09).
/// </summary>
internal static class ClientEndpoints
{
    public static void MapOAuthClients(this IEndpointRouteBuilder endpoints)
    {
        // AUTH-76: only an owner's interactive session, never a builder access key.
        var diagnostics = endpoints.MapGroup("/api/oauth/clients/{clientId}").RequireAuthorization().AddEndpointFilter(RecordAccess);
        diagnostics.MapGet("/sign-ins", async (string clientId, HttpContext http, OAuthStore store, ISiteDirectory sites) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var client = await OAuthApps.LiveAsync(store, sites, clientId, http.RequestAborted);
            if (client is null || client.OwnerUserId != SessionTokens.UserId(http.User)) return NotYours();
            return AuthJson.Ok(new { signIns = await store.SignInsAsync(client, http.RequestAborted) });
        });
        diagnostics.MapPost("/test", TestLoginAsync);
        var clients = endpoints.MapGroup("/api/oauth/clients").RequireAuthorization(AccessKeys.SessionOrKeyPolicy).AddEndpointFilter(RecordAccess);
        clients.MapGet("", async (
            HttpContext http, OAuthStore store, ISiteDirectory sites, ISmsSender sms, IEmailSender mail,
            IOptionsMonitor<IdentityOptions> options) =>
        {
            var userId = SessionTokens.UserId(http.User);
            var mine = new List<ClientJson>();
            // A client whose site was deleted or has another owner now is off, so it is not listed.
            foreach (var client in await store.ClientsOfAsync(userId, http.RequestAborted))
                if (await sites.FindAsync(client.ClientId, http.RequestAborted) is { } site && site.OwnerUserId == userId)
                    mine.Add(new ClientJson(client, site));
            return AuthJson.Ok(new ClientsJson(mine, new MethodsJson(sms.IsOn, mail.IsOn), options.CurrentValue.OAuthFreshProofSeconds, Scopes.All));
        });
        clients.MapPost("", async (HttpContext http, OAuthStore store, ISiteDirectory sites, IAuditLog audit) =>
        {
            var userId = SessionTokens.UserId(http.User);
            var name = (await AuthJson.ReadAsync<TurnOnRequest>(http))?.Site?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(name) || await sites.FindAsync(name, http.RequestAborted) is not { } site || site.OwnerUserId != userId)
                return NotYours();
            if (await store.TurnOnAsync(name, userId, http.RequestAborted) is not { } secret)
            {
                var client = await store.FindClientAsync(name, http.RequestAborted);
                return AuthJson.Ok(new ClientJson(client!, site));
            }

            await audit.RecordAsync(userId, "oauth.on", $"site {name}", null, http.RequestAborted);
            var made = await store.FindClientAsync(name, http.RequestAborted);
            return Results.Json(new SecretJson(made!, site, secret), AuthJson.Options, statusCode: StatusCodes.Status201Created);
        });
        clients.MapPost("/{clientId}/secret", async (string clientId, HttpContext http, OAuthStore store, ISiteDirectory sites, IAuditLog audit) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if (await sites.FindAsync(clientId, http.RequestAborted) is not { } site || site.OwnerUserId != userId
                || await store.NewSecretAsync(clientId, userId, http.RequestAborted) is not { } secret)
            {
                return NotYours();
            }

            await audit.RecordAsync(userId, "oauth.secret", $"site {clientId}", null, http.RequestAborted);
            var client = await store.FindClientAsync(clientId, http.RequestAborted);
            return AuthJson.Ok(new SecretJson(client!, site, secret));
        });
        clients.MapPut("/{clientId}/rules", async (
            string clientId, HttpContext http, OAuthStore store, ISiteDirectory sites, IAuditLog audit, ISmsSender sms, IEmailSender mail) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if (!await OwnsAsync(clientId, userId, store, sites, http.RequestAborted)) return NotYours();
            var request = await AuthJson.ReadAsync<RulesRequest>(http);
            if (request?.PhoneAllowed is not { } phone)
                return AuthJson.BadRequest("bad_request", "Send both policies, max_auth_age and phone_allowed.");
            if (AccountPolicies.Parse(request.AccountPolicy) is not { } account)
                return AuthJson.BadRequest("invalid_account_policy", "Unknown account policy.");
            if (MethodPolicies.Parse(request.MethodPolicy) is not { } method)
                return AuthJson.BadRequest("invalid_method_policy", "Unknown method policy.");
            if (ValidateMethod(method, request.MaxAuthAge, sms, mail) is { } error) return error;
            // AUTH-73: RS256 or ES256 exactly; never "none" or another algorithm.
            var alg = IdTokenAlgs.Parse(request.IdTokenAlg);
            if (request.IdTokenAlg is not null && alg is null)
                return AuthJson.BadRequest("invalid_id_token_alg", $"id_token_alg must be one of {string.Join(", ", IdTokenAlgs.All)}.");
            if (!await store.SetRulesAsync(clientId, userId, account, method, request.MaxAuthAge, phone, alg, http.RequestAborted)) return NotYours();

            await audit.RecordAsync(userId, "oauth.rules", Target(clientId),
                $"{AccountPolicies.Name(account)} {MethodPolicies.Name(method)} age={request.MaxAuthAge} phone={phone} alg={alg ?? "same"}",
                http.RequestAborted);
            return await AnswerAsync(clientId, userId, store, sites, http.RequestAborted);
        });
        clients.MapPut("/{clientId}/account-policy", async (string clientId, HttpContext http, OAuthStore store, ISiteDirectory sites, IAuditLog audit) =>
        {
            var userId = SessionTokens.UserId(http.User);
            var name = (await AuthJson.ReadAsync<AccountPolicyRequest>(http))?.AccountPolicy;
            // AUTH-57, AUTH-67: only an exact known name; anything else changes nothing.
            if (AccountPolicies.Parse(name) is not { } policy)
                return AuthJson.BadRequest("invalid_account_policy", $"The account policy must be one of {string.Join(", ", AccountPolicies.AllNames)}.");
            if (!await OwnsAsync(clientId, userId, store, sites, http.RequestAborted)
                || !await store.SetAccountPolicyAsync(clientId, userId, policy, http.RequestAborted))
            {
                return NotYours();
            }

            await audit.RecordAsync(userId, "oauth.account_policy", Target(clientId), AccountPolicies.Name(policy), http.RequestAborted);
            return await AnswerAsync(clientId, userId, store, sites, http.RequestAborted);
        });
        clients.MapPut("/{clientId}/method-policy", async (
            string clientId, HttpContext http, OAuthStore store, ISiteDirectory sites, IAuditLog audit, ISmsSender sms, IEmailSender mail) =>
        {
            var userId = SessionTokens.UserId(http.User);
            var request = await AuthJson.ReadAsync<MethodPolicyRequest>(http);
            // AUTH-58, AUTH-67: only an exact known name, a method this server can do, a positive age; else nothing changes.
            if (MethodPolicies.Parse(request?.MethodPolicy) is not { } policy)
                return AuthJson.BadRequest("invalid_method_policy", $"The method policy must be one of {string.Join(", ", MethodPolicies.AllNames)}.");
            if (ValidateMethod(policy, request!.MaxAuthAge, sms, mail) is { } error) return error;
            if (!await OwnsAsync(clientId, userId, store, sites, http.RequestAborted)
                || !await store.SetMethodPolicyAsync(clientId, userId, policy, request.MaxAuthAge, http.RequestAborted))
            {
                return NotYours();
            }

            await audit.RecordAsync(userId, "oauth.method_policy", Target(clientId),
                $"{MethodPolicies.Name(policy)} {request.MaxAuthAge?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "default"}",
                http.RequestAborted);
            return await AnswerAsync(clientId, userId, store, sites, http.RequestAborted);
        });
        clients.MapPut("/{clientId}/phone", async (string clientId, HttpContext http, OAuthStore store, ISiteDirectory sites, IAuditLog audit) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if ((await AuthJson.ReadAsync<PhoneRequest>(http))?.PhoneAllowed is not { } allowed)
                return AuthJson.BadRequest("bad_request", "Send {\"phone_allowed\":true} or {\"phone_allowed\":false}.");
            if (!await OwnsAsync(clientId, userId, store, sites, http.RequestAborted)
                || !await store.SetPhoneAllowedAsync(clientId, userId, allowed, http.RequestAborted))
            {
                return NotYours();
            }

            await audit.RecordAsync(userId, "oauth.phone", Target(clientId), allowed ? "on" : "off", http.RequestAborted);
            return await AnswerAsync(clientId, userId, store, sites, http.RequestAborted);
        });
        clients.MapDelete("/{clientId}", async (string clientId, HttpContext http, OAuthStore store, ISiteDirectory sites, IAuditLog audit) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if ((await sites.FindAsync(clientId, http.RequestAborted))?.OwnerUserId != userId
                || !await store.TurnOffAsync(clientId, userId, http.RequestAborted)) return NotYours();
            await audit.RecordAsync(userId, "oauth.off", $"site {clientId}", null, http.RequestAborted);
            return Results.NoContent();
        });

        var allowed = endpoints.MapGroup("/api/account/allowed-sites").RequireAuthorization().AddEndpointFilter(RecordAccess);
        allowed.MapGet("", async (HttpContext http, OAuthStore store, ISiteDirectory sites) =>
        {
            var list = new List<AllowedSiteJson>();
            foreach (var consent in await store.ConsentsOfAsync(SessionTokens.UserId(http.User), http.RequestAborted))
            {
                // AUTH-56: an app shows its name and where it returns; a site its address.
                var client = await store.FindClientAsync(consent.ClientId, http.RequestAborted);
                var url = client is { IsApp: true, RedirectUris: [var first, ..] } ? OAuthApps.Origin(first)
                    : (await sites.FindAsync(consent.ClientId, http.RequestAborted))?.Url;
                list.Add(new AllowedSiteJson(consent.ClientId, url, consent.Scopes.Split(' '), consent.Email, consent.CreatedAt, consent.Phone,
                    client is { IsApp: true } ? client.Name : null));
            }

            return AuthJson.Ok(new AllowedSitesJson(list));
        });
        allowed.MapDelete("/{clientId}", async (string clientId, HttpContext http, OAuthStore store) =>
            await store.RemoveConsentAsync(SessionTokens.UserId(http.User), clientId, http.RequestAborted)
                ? Results.NoContent()
                : AuthJson.Error(StatusCodes.Status404NotFound, "not_found", "This site is not in your list."));
    }

    // Sign for the owner's current session, with the saved policies and the contacts explicitly requested.
    // Only the decoded payload leaves this method. This never grants consent or issues an access or refresh token.
    private static async Task<IResult> TestLoginAsync(string clientId, HttpContext http, OAuthStore store, ISiteDirectory sites,
        SessionTokens sessions, IDbContextFactory<Data.IdentityDb> dbFactory, ISmsSender sms, IEmailSender mail,
        IOptionsMonitor<IdentityOptions> options, IConfiguration configuration, OAuthKey key, SigningKeys signing, TimeProvider time)
    {
        http.Response.Headers.CacheControl = "no-store";
        var userId = SessionTokens.UserId(http.User);
        var client = await OAuthApps.LiveAsync(store, sites, clientId, http.RequestAborted);
        if (client is null || client.OwnerUserId != userId) return NotYours();
        if (client.Policy() is not { } account || client.Methods() is not { } method)
            return AuthJson.BadRequest("invalid_policy", "Check the saved login rules in My apps.");

        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId && u.SuspendedAt == null, http.RequestAborted);
        var proofs = await sessions.ProofsAsync(http, userId);
        if (user is null || proofs is null || AuthenticationMethods.AuthTime(proofs) is not { } authTime)
            return AuthJson.Unauthorized();

        var issuer = TokenEndpoints.Issuer(configuration);
        var now = time.GetUtcNow();
        var step = MethodPolicies.IsPossible(method, sms.IsOn, mail.IsOn)
            ? MissingSteps.Next(account, method, user, proofs, now,
                client.MaxAuthAge ?? options.CurrentValue.OAuthFreshProofSeconds, sms.IsOn, mail.IsOn)
            : new MissingStep("method", []);
        var acr = step is null ? MethodPolicies.Name(method) : null;
        var claims = TokenEndpoints.Claims(key, issuer, client, user, string.Join(' ', client.Allowed),
            http.Request.Query["email"] == "true", client.PhoneAllowed && http.Request.Query["phone"] == "true", acr);
        if (step is not null)
            return AuthJson.Ok(new { result = "step", step = new { step.Reason, step.Choices }, claims });

        var token = await TokenEndpoints.SignAsync(signing, client, issuer, claims, now, options.CurrentValue.OAuthTokenMinutes,
            authTime, string.Join(' ', AuthenticationMethods.Amr(proofs)), acr, http.RequestAborted);
        var payload = JsonElement.Parse(Base64Url.DecodeFromChars(token.Split('.')[1]));
        return AuthJson.Ok(new { result = "ok", alg = client.IdTokenAlg, claims = payload });
    }

    /// <summary>AUTH-40, AUTH-56: the caller owns this client: an app by its row, a site client by its site (asked of Sites).</summary>
    private static async Task<bool> OwnsAsync(string clientId, long userId, OAuthStore store, ISiteDirectory sites, CancellationToken cancellationToken) =>
        await store.AppOfAsync(clientId, userId, cancellationToken) is not null
        || (await sites.FindAsync(clientId, cancellationToken))?.OwnerUserId == userId;

    /// <summary>The client after a change: an app as in its own list, a site client with its return addresses.</summary>
    private static async Task<IResult> AnswerAsync(string clientId, long userId, OAuthStore store, ISiteDirectory sites, CancellationToken cancellationToken)
    {
        var client = await store.FindClientAsync(clientId, cancellationToken);
        if (client is null || client.OwnerUserId != userId) return NotYours();
        if (client.IsApp) return AuthJson.Ok(new AppJson(client));
        return await sites.FindAsync(clientId, cancellationToken) is { } site && site.OwnerUserId == userId
            ? AuthJson.Ok(new ClientJson(client, site))
            : NotYours();
    }

    private static string Target(string clientId) => clientId.StartsWith(OAuthApps.IdPrefix, StringComparison.Ordinal) ? $"app {clientId}" : $"site {clientId}";

    private static IResult? ValidateMethod(MethodPolicy policy, int? age, ISmsSender sms, IEmailSender mail)
    {
        if (age is <= 0)
            return AuthJson.BadRequest("invalid_max_auth_age", "max_auth_age must be a number of seconds above 0, or null for the server's value.");
        return MethodPolicies.IsPossible(policy, sms.IsOn, mail.IsOn) ? null
            : AuthJson.BadRequest("method_unavailable", Unavailable(policy, sms.IsOn, mail.IsOn));
    }

    /// <summary>AUTH-67: why a method policy cannot be saved on this server.</summary>
    private static string Unavailable(MethodPolicy policy, bool smsOn, bool emailOn) => $"{MethodPolicies.Name(policy)} needs " + policy switch
    {
        MethodPolicy.EmailOrPhoneAuthentication => "SMS or email codes, and this server sends neither.",
        MethodPolicy.EmailAuthentication => "email codes, and email login is off on this server.",
        MethodPolicy.PhoneAuthentication => "SMS codes, and this server has no SMS provider.",
        _ when !smsOn && !emailOn => "SMS and email codes, and this server sends neither.",
        _ when !smsOn => "SMS codes too, and this server has no SMS provider.",
        _ => "email codes too, and email login is off on this server.",
    };

    private static IResult NotYours() => AuthJson.Error(StatusCodes.Status404NotFound, "site_not_found",
        "You have no site with this name, or Login with Dalan is not on for it. Reserve the name in My apps first.");

    internal static async ValueTask<object?> RecordAccess(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        await http.RequestServices.GetRequiredService<IAccessLog>().RecordAsync(AccessActor.User,
            SessionTokens.UserId(http.User), http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        return await next(context);
    }
}
