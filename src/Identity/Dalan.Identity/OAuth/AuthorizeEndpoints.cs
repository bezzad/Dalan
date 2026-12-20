using System.Globalization;
using System.Text.RegularExpressions;
using Dalan.Admin.Contracts;
using Dalan.Identity.Data;
using Dalan.Identity.Sessions;
using Dalan.Notification.Contracts;
using Dalan.Sites.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Dalan.Identity.OAuth;

/// <summary>What the consent screen posts: the query of its own address as the site sent it, and the person's answer.</summary>
internal sealed record AuthorizeRequest(string? Query, string? Answer, bool Email, bool Phone = false);

/// <summary>
/// AUTH-41: what the consent screen shows. AUTH-61: the user's own phone only when the app may ask for it (scope
/// <c>phone</c> and the app's switch); its tick is off at first.
/// </summary>
internal sealed record ConsentJson(
    string ClientId, string Url, string Name, string? Username, string? Email, string[] Scopes, bool AskEmail, string? Phone = null,
    bool AskPhone = false, string? AppName = null, string? AppDescription = null, string? AppLogo = null);

internal sealed record ConsentAnswer(ConsentJson Consent);

/// <summary>
/// AUTH-60: the one missing step: the app (its id and address), why (<c>account</c> or <c>method</c>), the choices (one of
/// <c>add_email</c>, <c>add_phone</c>, <c>prove_email</c>, <c>prove_phone</c>; two when either will do) and the account's own
/// email and phone, proven or not, for the page to fill in. Never another account's contact.
/// </summary>
internal sealed record StepJson(string ClientId, string Url, string Reason, string[] Choices, string? Email, string? Phone);

internal sealed record StepAnswer(StepJson Step);

/// <summary>The page goes to this address: back to the site, with a code or an error.</summary>
internal sealed record RedirectAnswer(string Redirect)
{
    internal string Outcome { get; init; } = "ok";
}

internal sealed record CallbackError(string Error, string Message, string? RedirectUri, string?[] Accepted, bool Site);

/// <summary>
/// AUTH-41: the authorize step. <c>GET /oauth/authorize</c> is Dalan's own page (the client draws the login and the consent);
/// the page posts the query here. The session cookie is SameSite=Strict and the Origin must be this host's, so another site
/// cannot post it. A bad client or return address is an error on Dalan's page; any other error goes back to the site.
/// </summary>
internal static partial class AuthorizeEndpoints
{
    public static void MapAuthorize(this IEndpointRouteBuilder endpoints) => endpoints.MapPost("/oauth/authorize", AuthorizeAsync)
        .AddEndpointFilter<OAuthLimitFilter>().AddEndpointFilter<SignInFilter>();

    private static async Task<IResult> AuthorizeAsync(
        HttpContext http, ISiteDirectory sites, OAuthStore store, IAccessLog accessLog, IDbContextFactory<IdentityDb> dbFactory,
        SessionTokens sessions, TimeProvider time, IOptionsMonitor<IdentityOptions> options, ISmsSender sms, IEmailSender mail,
        IConfiguration configuration)
    {
        if (!SameOrigin(http))
            return AuthJson.Error(StatusCodes.Status403Forbidden, "bad_origin", "This call must come from Dalan's own page.");
        if (await AuthJson.ReadAsync<AuthorizeRequest>(http) is not { Query: { } text } body)
            return AuthJson.BadRequest("bad_request", "Send {\"query\":\"<the query of /oauth/authorize>\",\"answer\":null|\"allow\"|\"deny\"}.");

        var query = QueryHelpers.ParseQuery(text);
        var clientId = One(query, "client_id");
        var redirect = One(query, "redirect_uri");
        var row = clientId is null ? null : await store.FindClientAsync(clientId, http.RequestAborted);
        var iss = TokenEndpoints.Issuer(configuration);
        SiteLoginInfo? site = null;
        ClientRow? client;
        bool clientOn;
        ReturnKind kind;
        string siteUrl;
        long ownerUserId;
        if (row is { IsApp: true })
        {
            // AUTH-56: an app returns only to one of its registered addresses, exactly (a loopback one on any port).
            var matches = OAuthApps.Matches(redirect, row.RedirectUris);
            SignInFilter.Authorize(http, row, matches ? redirect : null, query, iss);
            if (!matches) return BadCallback(redirect, row.RedirectUris, site: false);

            (client, clientOn, kind, siteUrl, ownerUserId) = (row, true, ReturnKind.Site, OAuthApps.Origin(redirect!), row.OwnerUserId);
        }
        else
        {
            site = clientId is null ? null : await sites.FindAsync(clientId, http.RequestAborted);
            client = site is null ? null : row;
            clientOn = client is not null && client.OwnerUserId == site!.OwnerUserId;
            // SITE-39: a site in mode passkey takes its proxy's return too, only to add a passkey of its owner.
            var passkeySite = site?.PasskeyAddLoginMinutes is not null;
            if (site is null || (!clientOn && !site.ProxyLogin && !passkeySite)) return BadClient(clientId);

            // AUTH-55: the site's own host or one of its active own domains.
            (kind, siteUrl) = ReturnAddress.Check(redirect, [site.Url, .. site.OtherUrls ?? []]);
            var rejected = kind == ReturnKind.Bad || (kind == ReturnKind.Proxy && !site.ProxyLogin && !passkeySite);
            if (clientOn) SignInFilter.Authorize(http, client!, rejected ? null : redirect, query, iss);
            if (rejected)
                return BadCallback(redirect, [site.Url + "/…", .. (site.OtherUrls ?? []).Select(url => url + "/…"),
                    "http://localhost:<port>/…"], site: true);
            if (kind != ReturnKind.Proxy && !clientOn) return BadClient(clientId);
            ownerUserId = site.OwnerUserId;
        }

        var addingPasskey = kind == ReturnKind.Proxy && !site!.ProxyLogin;

        // From here the return address is the site's own, so errors go back to it (RFC 6749 section 4.1.2.1).
        var state = One(query, "state");
        var scopes = (One(query, "scope") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var challenge = One(query, "code_challenge");
        if (One(query, "response_type") != "code") return Back(iss, redirect!, state, "unsupported_response_type");
        if (!scopes.Contains(Scopes.OpenId)) return Back(iss, redirect!, state, "invalid_scope");
        if (One(query, "code_challenge_method") != "S256" || challenge is null || !ChallengePattern().IsMatch(challenge))
            return Back(iss, redirect!, state, "invalid_request",
                "Use PKCE. Send code_challenge_method=S256 and code_challenge as the base64url SHA-256 of your code_verifier.");

        // AUTH-59: prompt (none alone), max_age (seconds, 0 or more).
        var prompt = (One(query, "prompt") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        var silent = prompt.Contains("none");
        if (silent && prompt.Count > 1) return Back(iss, redirect!, state, "invalid_request");
        int? maxAge = null;
        if (query.ContainsKey("max_age"))
        {
            if (!int.TryParse(One(query, "max_age"), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
                return Back(iss, redirect!, state, "invalid_request");
            maxAge = seconds;
        }

        // AUTH-69: Cancel on any step, or Deny on the consent: back to the app, nothing saved for it.
        var key = OAuthStore.RequestKey(clientId!, redirect!, state, challenge);
        if (body.Answer == "deny" && !addingPasskey)
        {
            await store.EndRequestAsync(key, http.RequestAborted);
            return Back(iss, redirect!, state, "access_denied");
        }

        if (!(http.User.Identity?.IsAuthenticated ?? false))
        {
            // AUTH-69: prompt=none never shows a screen.
            return silent
                ? Back(iss, redirect!, state, "login_required")
                : AuthJson.Error(StatusCodes.Status401Unauthorized, "login_required", "Log in to Dalan first.");
        }

        var userId = SessionTokens.UserId(http.User);
        await accessLog.RecordAsync(AccessActor.User, userId, http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);

        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, http.RequestAborted);
        if (user is null) return AuthJson.Unauthorized();

        // AUTH-56: an app gets only the scopes its owner allowed (a site client: all of them).
        var granted = clientOn ? [.. Scopes.Known(scopes).Where(client!.Allowed.Contains)] : Scopes.Known(scopes);
        var askEmail = granted.Contains(Scopes.Email) && user.Email is not null;
        // AUTH-61: the phone only with its scope, the app's switch and (below) the user's tick.
        var askPhone = granted.Contains(Scopes.Phone) && clientOn && client!.PhoneAllowed && user.Phone is not null;
        bool email;
        var phone = false;
        LoginProof? proof = null;
        string? asksAccount = null;
        if (addingPasskey)
        {
            // SITE-39: only the owner, with a fresh login in this browser; no consent, the site is the owner's own.
            if (userId != ownerUserId)
                return AuthJson.Error(StatusCodes.Status403Forbidden, "owner_only", "Only the owner of this site can add a passkey to it.");
            var loggedIn = await sessions.LoginTimeAsync(http, userId);
            if (loggedIn is null || loggedIn < time.GetUtcNow().AddMinutes(-site!.PasskeyAddLoginMinutes!.Value))
                return AuthJson.Error(StatusCodes.Status401Unauthorized, "fresh_login_required", "Log in to Dalan again to add a passkey.");
            email = false;
        }
        else
        {
            // AUTH-57, AUTH-58: both policies from the client's row only; acr_values may only make the method policy stronger
            // (AUTH-59). The site's own proxy login (SITE-26) is the same client. A value this server does not know, or a
            // method it has turned off since the save (AUTH-67): temporarily_unavailable.
            var account = AccountPolicies.Default;
            var method = MethodPolicies.Default;
            var maxAuthAge = options.CurrentValue.OAuthFreshProofSeconds;
            if (clientOn)
            {
                if (client!.Policy() is not { } saved || client.Methods() is not { } savedMethod)
                    return Back(iss, redirect!, state, "temporarily_unavailable");
                account = saved;
                method = savedMethod;
                maxAuthAge = client.MaxAuthAge ?? maxAuthAge;
            }

            // AUTH-75: the app may ask for a stronger account requirement; an unknown value is the app's mistake.
            if (query.ContainsKey("dalan_account"))
            {
                if (AccountPolicies.Parse(One(query, "dalan_account")) is not { } askedAccount)
                {
                    return Back(iss, redirect!, state, "invalid_request",
                        $"dalan_account must be one of {string.Join(", ", AccountPolicies.AllNames)}.");
                }

                account = AccountPolicies.Combine(account, askedAccount);
                asksAccount = AccountPolicies.Name(account);
            }

            var asked = (One(query, "acr_values") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(value => MethodPolicies.FromAcr(iss, value)).FirstOrDefault(policy => policy is not null);
            if (asked is { } more) method = MethodPolicies.Stronger(method, more);
            if (!MethodPolicies.IsPossible(method, sms.IsOn, mail.IsOn)) return Back(iss, redirect!, state, "temporarily_unavailable");

            // AUTH-59: prompt=login and max_age need a login newer than the request's start (or within max_age).
            var now = time.GetUtcNow();
            var started = await store.StartRequestAsync(key, http.RequestAborted);
            var proofs = await sessions.ProofsAsync(http, userId) ?? [];
            var authTime = AuthenticationMethods.AuthTime(proofs);
            var stale = authTime is not { } at
                || (prompt.Contains("login") && at < started)
                || (maxAge is { } age && at < now.AddSeconds(-age) && at < started);
            if (stale)
            {
                if (silent) return await EndAsync(store, key, iss, redirect!, state, "login_required", http);
                if (await TooManyAsync(store, options, key, "login", http)) return await EndAsync(store, key, iss, redirect!, state, "access_denied", http);
                // 403, not 401: the session is fine, so the page must not refresh it and try again (CLI-11).
                return AuthJson.Error(StatusCodes.Status403Forbidden, "login_again", "This app asks you to log in to Dalan again.");
            }

            // AUTH-60: the one missing step, on Dalan's page, with the app's name and the reason.
            if (MissingSteps.Next(account, method, user, proofs, now, maxAuthAge, sms.IsOn, mail.IsOn) is { } step)
            {
                if (step.Choices.Length == 0) return await EndAsync(store, key, iss, redirect!, state, "temporarily_unavailable", http);
                if (silent) return await EndAsync(store, key, iss, redirect!, state, "interaction_required", http);
                if (await TooManyAsync(store, options, key, step.Key, http)) return await EndAsync(store, key, iss, redirect!, state, "access_denied", http);
                return AuthJson.Ok(new StepAnswer(new StepJson(clientId!, siteUrl, step.Reason, step.Choices,
                    user.Email ?? user.UnverifiedEmail, user.Phone ?? user.UnverifiedPhone)));
            }

            proof = new LoginProof(authTime!.Value, AuthenticationMethods.Amr(proofs), method);
            switch (body.Answer)
            {
                case null:
                    var consent = await store.FindConsentAsync(userId, clientId!, http.RequestAborted);
                    if (consent is null || consent.OwnerUserId != ownerUserId || !Scopes.Covers(consent.Scopes, granted)
                        || prompt.Contains("consent"))
                    {
                        if (silent) return await EndAsync(store, key, iss, redirect!, state, "consent_required", http);
                        return AuthJson.Ok(new ConsentAnswer(new ConsentJson(clientId!, siteUrl, user.DisplayName, user.Username,
                            user.Email, granted, askEmail, askPhone ? user.Phone : null, askPhone, AppOf(client)?.Name, AppOf(client)?.Description,
                            AppOf(client) is { HasLogo: true } ? OAuthApps.LogoPath(clientId!) : null)));
                    }

                    email = consent.Email && askEmail;
                    phone = consent.Phone && askPhone;
                    break;
                case "allow":
                    email = body.Email && askEmail;
                    phone = body.Phone && askPhone;
                    await store.SaveConsentAsync(userId, clientId!, ownerUserId, string.Join(' ', granted), email, phone,
                        http.RequestAborted);
                    break;
                default:
                    return AuthJson.BadRequest("bad_request", "The answer must be \"allow\", \"deny\" or null.");
            }

            await store.EndRequestAsync(key, http.RequestAborted);
        }

        var code = await store.NewCodeAsync(clientId!, userId, redirect!, challenge, One(query, "nonce"), string.Join(' ', granted), email,
            phone, kind == ReturnKind.Proxy, proof, asksAccount, http.RequestAborted);
        return AuthJson.Ok(new RedirectAnswer(QueryHelpers.AddQueryString(redirect!, Without(new() { ["code"] = code, ["state"] = state, ["iss"] = iss }))));
    }

    /// <summary>AUTH-69: one more round of this step; true when its failed rounds reached <c>Identity:OAuthStepTries</c>.</summary>
    private static async Task<bool> TooManyAsync(OAuthStore store, IOptionsMonitor<IdentityOptions> options, byte[] key, string step, HttpContext http) =>
        await store.StepRoundAsync(key, step, http.RequestAborted) >= options.CurrentValue.OAuthStepTries;

    /// <summary>The request ends with an error that goes back to the app.</summary>
    private static async Task<IResult> EndAsync(
        OAuthStore store, byte[] key, string iss, string redirect, string? state, string error, HttpContext http)
    {
        await store.EndRequestAsync(key, http.RequestAborted);
        return Back(iss, redirect, state, error);
    }

    /// <summary>AUTH-56: the client when it is an app, so the consent shows its own name, description and logo.</summary>
    private static ClientRow? AppOf(ClientRow? client) => client is { IsApp: true } ? client : null;

    private static IResult BadClient(string? clientId) => Results.Json(new
    {
        error = "invalid_client",
        message = "Check client_id in My apps. For a site, turn on Login with Dalan first.",
        clientId = clientId is { Length: 26 } && clientId.StartsWith(OAuthApps.IdPrefix, StringComparison.Ordinal)
            && clientId.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-') ? clientId : null,
    }, AuthJson.Options, statusCode: StatusCodes.Status400BadRequest);

    private static IResult BadCallback(string? sent, string[] accepted, bool site) =>
        Results.Json(new CallbackError("invalid_redirect_uri",
            site ? "Use a path on a listed host, outside /.dalan/, or localhost for development."
                : "Match redirect_uri exactly, including the path, query and trailing slash. Check the registered URLs in My apps.",
            SignInFilter.DisplayUrl(sent), site ? accepted : accepted.Select(SignInFilter.DisplayUrl).OfType<string>().ToArray(), site),
            AuthJson.Options, statusCode: StatusCodes.Status400BadRequest);

    /// <summary>AUTH-66 (RFC 9207): every answer that goes back to the app names Dalan as its issuer, so a client that talks to
    /// several providers can tell which one answered (mix-up attack).</summary>
    private static IResult Back(string iss, string redirect, string? state, string error, string? description = null) =>
        AuthJson.Ok(new RedirectAnswer(QueryHelpers.AddQueryString(redirect,
            Without(new() { ["error"] = error, ["error_description"] = description, ["state"] = state, ["iss"] = iss }))) { Outcome = error });

    private static Dictionary<string, string?> Without(Dictionary<string, string?> values) =>
        values.Where(pair => pair.Value is not null).ToDictionary();

    /// <summary>One value; a parameter that is missing, empty or given twice counts as missing.</summary>
    internal static string? One(Dictionary<string, StringValues> query, string name) =>
        query.TryGetValue(name, out var values) && values.Count == 1 && !string.IsNullOrEmpty(values[0]) ? values[0] : null;

    /// <summary>The page that posts is on this host. Not the scheme: behind the front proxy the server itself talks plain HTTP.</summary>
    internal static bool SameOrigin(HttpContext http) =>
        Uri.TryCreate(http.Request.Headers.Origin.ToString(), UriKind.Absolute, out var origin)
        && string.Equals(origin.Authority, http.Request.Host.Value, StringComparison.OrdinalIgnoreCase);

    /// <summary>RFC 7636: a base64url SHA-256 is 43 characters.</summary>
    [GeneratedRegex("^[A-Za-z0-9_-]{43}$")]
    private static partial Regex ChallengePattern();
}

/// <summary>
/// AUTH-42, AUTH-43, AUTH-61, AUTH-62: the scopes Dalan knows; any other is left out, as OpenID Connect says.
/// <c>offline_access</c> asks for a refresh token; the consent screen names it.
/// </summary>
internal static class Scopes
{
    public const string OpenId = "openid";
    public const string Profile = "profile";
    public const string Email = "email";
    public const string Phone = "phone";
    public const string OfflineAccess = "offline_access";

    public static readonly string[] All = [OpenId, Profile, Email, Phone, OfflineAccess];

    public static string[] Known(IEnumerable<string> asked) => [.. All.Where(asked.Contains)];

    public static bool Covers(string given, IEnumerable<string> asked)
    {
        var have = given.Split(' ');
        return asked.All(have.Contains);
    }
}
