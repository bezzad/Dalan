using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dalan.Admin.Contracts;
using Dalan.Identity.Data;
using Dalan.Identity.Users;
using Dalan.Sites.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dalan.Identity.OAuth;

/// <summary>An error as OAuth 2.0 writes it (RFC 6749 section 5.2).</summary>
internal sealed record OAuthErrorJson(string Error, string ErrorDescription);

/// <summary>
/// AUTH-42: the token answer. AUTH-62: <see cref="RefreshToken"/> only with <c>offline_access</c>; <see cref="IdToken"/> only
/// when the scope has <c>openid</c> (a refresh may ask for less).
/// </summary>
internal sealed record TokenJson(
    string AccessToken, string TokenType, int ExpiresIn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? IdToken, string Scope,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RefreshToken);

/// <summary>AUTH-42: what a library reads first. Fixed, but for the addresses.</summary>
internal sealed record DiscoveryJson(
    string Issuer, string AuthorizationEndpoint, string TokenEndpoint, string UserinfoEndpoint, string JwksUri,
    string[] ResponseTypesSupported, string[] ResponseModesSupported, string[] GrantTypesSupported, string[] SubjectTypesSupported,
    string[] IdTokenSigningAlgValuesSupported, string[] ScopesSupported, string[] TokenEndpointAuthMethodsSupported,
    string[] ClaimsSupported, string[] CodeChallengeMethodsSupported, string[] AcrValuesSupported, bool ClaimsParameterSupported,
    string[] AmrValuesSupported, string[] PromptValuesSupported, string RevocationEndpoint,
    string[] RevocationEndpointAuthMethodsSupported, string EndSessionEndpoint, bool AuthorizationResponseIssParameterSupported);

/// <summary>
/// AUTH-70: the policy evidence of one login for one client, about the account, never its address or number. A missing claim
/// is never "verified": every value is written, true or false.
/// </summary>
internal sealed record PolicyEvidence(
    string AccountRequirement, bool AccountSatisfied, string AuthenticationRequirement, bool AuthenticationSatisfied,
    bool EmailVerified, bool PhoneVerified);

/// <summary>
/// AUTH-42: the token step (authorization code with PKCE, AUTH-62 refresh), the ID token, user info, discovery, the keys and
/// (AUTH-63, RFC 7009) revocation: standard OpenID Connect, so every library works. AUTH-43, AUTH-61: only the claims the
/// person agreed to. The access and refresh tokens are opaque (only their hashes are kept).
/// </summary>
internal static class TokenEndpoints
{
    public const string AuthorizationCode = "authorization_code";
    public const string RefreshToken = "refresh_token";

    public static void MapTokens(this IEndpointRouteBuilder endpoints)
    {
        // AUTH-71: a limit per address on each door. AUTH-72: the discovery and the keys are public, so a browser app on any
        // origin reads them.
        endpoints.MapPost("/oauth/token", TokenAsync).AddEndpointFilter<OAuthLimitFilter>().AddEndpointFilter<SignInFilter>();
        endpoints.MapPost("/oauth/revoke", RevokeAsync).AddEndpointFilter<OAuthLimitFilter>();
        endpoints.MapMethods("/oauth/userinfo", [HttpMethods.Get, HttpMethods.Post], UserInfoAsync).AddEndpointFilter<OAuthLimitFilter>();
        endpoints.MapGet("/.well-known/openid-configuration", (IConfiguration configuration, HttpContext http) =>
        {
            BrowserApps.AllowAny(http);
            return AuthJson.Ok(Discovery(Issuer(configuration)));
        });
        endpoints.MapGet("/oauth/jwks", async (SigningKeys keys, HttpContext http) =>
        {
            BrowserApps.AllowAny(http);
            return AuthJson.Ok(await keys.JwksAsync(http.RequestAborted));
        });
    }

    /// <summary>Dalan's own address (Admin:SiteUrl), with no slash at the end: the issuer of every ID token.</summary>
    public static string Issuer(IConfiguration configuration) => (configuration["Admin:SiteUrl"] ?? "").TrimEnd('/');

    /// <summary>AUTH-70: the name of the policy claim: Dalan's issuer plus <c>/policy</c> (<c>https://dalanet.ir/policy</c>).</summary>
    public static string PolicyClaim(string issuer) => $"{issuer}/policy";

    /// <summary>AUTH-56: <c>none</c> for a public app (PKCE only).</summary>
    private static readonly string[] ClientAuthMethods = ["client_secret_basic", "client_secret_post", "none"];

    private static DiscoveryJson Discovery(string issuer) => new(
        issuer, $"{issuer}/oauth/authorize", $"{issuer}/oauth/token", $"{issuer}/oauth/userinfo", $"{issuer}/oauth/jwks",
        ["code"], ["query"], [AuthorizationCode, RefreshToken], ["pairwise"], IdTokenAlgs.All,
        Scopes.All, ClientAuthMethods,
        ["sub", "iss", "aud", "exp", "iat", "nonce", "auth_time", "acr", "amr", "name", "preferred_username", "email", "email_verified",
            "phone_number", "phone_number_verified", PolicyClaim(issuer)],
        ["S256"],
        // AUTH-59, AUTH-68: the acr of each method policy; the claims parameter is not read; every amr value Dalan may give.
        [.. MethodPolicies.AllNames.Select(name => MethodPolicies.Acr(issuer, MethodPolicies.Parse(name)!.Value))], false,
        [.. AuthenticationMethods.All], ["none", "login", "consent"], $"{issuer}/oauth/revoke", ClientAuthMethods,
        // AUTH-64: RP-Initiated Logout 1.0. AUTH-66: RFC 9207, iss in every authorization response.
        $"{issuer}/oauth/logout", true);

    private static async Task<IResult> TokenAsync(
        HttpContext http, OAuthStore store, OAuthKey key, SigningKeys signing, ISiteDirectory sites, IAccessLog accessLog,
        IDbContextFactory<IdentityDb> dbFactory, IOptionsMonitor<IdentityOptions> options, IConfiguration configuration, TimeProvider time,
        OAuthLimits limits)
    {
        NoStore(http);
        if (!http.Request.HasFormContentType) return Error("invalid_request", "Send the form as application/x-www-form-urlencoded.");
        var form = await http.Request.ReadFormAsync(http.RequestAborted);
        // AUTH-71: a limit per client too, counted before its secret is checked, so many addresses cannot guess at it.
        if (ClientOf(http, form).ClientId is { } asked && limits.Check("client:" + asked) is { } wait) return OAuthLimits.TooMany(http, wait);
        // AUTH-72: even a grant error should be readable from a registered browser origin.
        var (client, problem) = await ClientAsync(http, form, store, sites, log: true);
        if (client is not null) BrowserApps.Allow(http, client);
        var grant = form["grant_type"].ToString();
        if (grant is not (AuthorizationCode or RefreshToken))
            return Error("unsupported_grant_type", "Only grant_type=authorization_code and grant_type=refresh_token are supported.");

        // AUTH-66 (RFC 6749 section 5.2): wrong or missing client authentication is 401 invalid_client.
        if (client is null) return BadClient(http, problem);

        // ADM-01: the site's server is the owner's; its address is recorded.
        await accessLog.RecordAsync(AccessActor.User, client.OwnerUserId, http.Connection.RemoteIpAddress, http.Connection.RemotePort,
            http.RequestAborted);
        var issuer = Issuer(configuration);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        if (grant == RefreshToken) return await RefreshAsync(http, form, client, store, key, signing, db, options, issuer, time);

        var code = form["code"].ToString();
        var row = code.Length == 0 ? null : await store.FindCodeAsync(code, http.RequestAborted);
        if (row is null || row.Proxy || row.ClientId != client.ClientId) return BadGrant();
        SignInFilter.Token(http, client, form, row);
        // Spent before the other checks, so a stolen code cannot be tried again with other values.
        if (!await store.SpendCodeAsync(code, http.RequestAborted)) return BadGrant();
        if (form["redirect_uri"] != row.RedirectUri)
            return Error("invalid_grant", "Send exactly the same redirect_uri as at authorize, including the final slash. Start a new login.");
        if (!Pkce.Matches(form["code_verifier"].ToString(), row.Challenge))
            return Error("invalid_grant", "The PKCE code_verifier is missing or does not match the challenge. Start a new login.");

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == row.UserId && u.SuspendedAt == null, http.RequestAborted);
        // AUTH-57: checked again here, so a policy made stronger, or a contact removed, after the code stops the tokens.
        if (user is null) return BadGrant();
        if (PolicyRefusal(client, user, row.Acr, row.Scopes, row.AskedAccount) is { } refusal) return refusal;

        var family = OAuthStore.Hash(code);
        var phone = row.Phone && client.PhoneAllowed;
        string? refresh = null;
        // AUTH-62: a refresh token only with offline_access, which the consent screen named.
        if (row.Scopes.Split(' ').Contains(Scopes.OfflineAccess))
        {
            refresh = await store.NewRefreshAsync(family, client.ClientId, user.Id, row.Scopes, row.Email, phone, row.AuthTime, row.Amr,
                row.Acr, store.RefreshEnd(), row.AskedAccount, http.RequestAborted);
        }

        return await IssueAsync(http, store, key, signing, options, time, issuer, client, user, family, row.Scopes, row.Email, phone, row.Nonce,
            row.AuthTime, row.Amr, row.Acr, refresh, row.AskedAccount);
    }

    /// <summary>
    /// AUTH-62: a refresh token for new tokens. It rotates; one that comes twice ends its family. The client, the consent, the
    /// account and both policies are checked again; the scope may only shrink; the login's <c>auth_time</c>, <c>amr</c> and
    /// <c>acr</c> stay (a refresh is not a new login); there is no <c>nonce</c>.
    /// </summary>
    private static async Task<IResult> RefreshAsync(
        HttpContext http, IFormCollection form, ClientRow client, OAuthStore store, OAuthKey key, SigningKeys signing, IdentityDb db,
        IOptionsMonitor<IdentityOptions> options, string issuer, TimeProvider time)
    {
        var token = form["refresh_token"].ToString();
        if (token.Length == 0) return Error("invalid_request", "Send refresh_token.");
        string[]? asked = form.ContainsKey("scope") ? form["scope"].ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries) : null;

        var (use, row) = await store.UseRefreshAsync(token, client.ClientId,
            have => asked is null || asked.All(have.Scopes.Split(' ').Contains), http.RequestAborted);
        if (use == RefreshUse.Refused) return Error("invalid_scope", "A refresh may ask only for the scopes of the first login, or fewer.");
        if (use != RefreshUse.Spent || row is null) return BadRefresh();

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == row.UserId && u.SuspendedAt == null, http.RequestAborted);
        var consent = user is null ? null : await store.FindConsentAsync(user.Id, client.ClientId, http.RequestAborted);
        if (user is null || consent is null || consent.OwnerUserId != client.OwnerUserId || !Scopes.Covers(consent.Scopes, row.Scopes.Split(' ')))
            return BadRefresh();
        if (PolicyRefusal(client, user, row.Acr, row.Scopes, row.AskedAccount) is { } refusal) return refusal;

        // AUTH-61, AUTH-63: a tick taken back on the consent, or the app's phone switch turned off, stops that claim.
        var email = row.Email && consent.Email;
        var phone = row.Phone && consent.Phone && client.PhoneAllowed;
        var refresh = await store.NewRefreshAsync(row.CodeHash, client.ClientId, user.Id, row.Scopes, email, phone, row.AuthTime, row.Amr,
            row.Acr, row.ExpiresAt, row.AskedAccount, http.RequestAborted);
        var scopes = asked is null ? row.Scopes : string.Join(' ', Scopes.All.Where(asked.Contains));
        return await IssueAsync(http, store, key, signing, options, time, issuer, client, user, row.CodeHash, scopes, email, phone, null,
            row.AuthTime, row.Amr, row.Acr, refresh, row.AskedAccount);
    }

    /// <summary>AUTH-57, AUTH-58: the account must meet the client's account policy now, and the login its method policy now.</summary>
    private static IResult? PolicyRefusal(ClientRow client, User user, string? acr, string scopes, string? askedAccount)
    {
        // AUTH-56: an app whose owner took a scope away gives it no more.
        if (!Scopes.Covers(string.Join(' ', client.Allowed), scopes.Split(' ')))
            return Error("invalid_grant", "This app may no longer ask for one of these scopes. Log the person in again.");
        // AUTH-75: with what the app asked for at authorize.
        if (AccountPolicies.Effective(client.AccountPolicy, askedAccount) is not { } policy || !AccountPolicies.IsMet(policy, user))
            return Error("invalid_grant", "The account no longer meets this client's account policy. Log the person in again.");
        // AUTH-58: a method policy made stronger after the login needs a new login.
        if (acr is { } metName && (client.Methods() is not { } methods || MethodPolicies.Parse(metName) is not { } met
            || !MethodPolicies.Covers(met, methods)))
        {
            return Error("invalid_grant", "The login no longer meets this client's authentication policy. Log the person in again.");
        }

        return null;
    }

    /// <summary>The access token and, with <c>openid</c>, the ID token of one login.</summary>
    private static async Task<IResult> IssueAsync(
        HttpContext http, OAuthStore store, OAuthKey key, SigningKeys signing, IOptionsMonitor<IdentityOptions> options, TimeProvider time,
        string issuer,
        ClientRow client, User user, byte[] family, string scopes, bool email, bool phone, string? nonce, DateTimeOffset? authTime,
        string? amr, string? acr, string? refresh, string? askedAccount)
    {
        var minutes = options.CurrentValue.OAuthTokenMinutes;
        string? idToken = null;
        if (scopes.Split(' ').Contains(Scopes.OpenId))
        {
            var claims = Claims(key, issuer, client, user, scopes, email, phone, acr, askedAccount);
            if (nonce is not null) claims["nonce"] = nonce;
            idToken = await SignAsync(signing, client, issuer, claims, time.GetUtcNow(), minutes, authTime, amr, acr, http.RequestAborted);
        }

        var accessToken = await store.NewTokenAsync(family, client.ClientId, user.Id, scopes, email, phone, acr, askedAccount, http.RequestAborted);
        return AuthJson.Ok(new TokenJson(accessToken, "Bearer", minutes * 60, idToken, scopes, refresh));
    }

    /// <summary>AUTH-68, AUTH-76: the same proof claims and signature for a code, refresh and owner test.</summary>
    internal static async Task<string> SignAsync(SigningKeys signing, ClientRow client, string issuer, Dictionary<string, object> claims,
        DateTimeOffset now, int minutes, DateTimeOffset? authTime, string? amr, string? acr, CancellationToken cancellationToken)
    {
        if (authTime is { } at) claims["auth_time"] = at.ToUnixTimeSeconds();
        if (acr is { } met && MethodPolicies.Parse(met) is { } metPolicy) claims["acr"] = MethodPolicies.Acr(issuer, metPolicy);
        if (amr is { } methods) claims["amr"] = methods.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = client.ClientId,
            Claims = claims,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = now.AddMinutes(minutes).UtcDateTime,
            SigningCredentials = new SigningCredentials(await signing.CurrentAsync(client.IdTokenAlg, cancellationToken), client.IdTokenAlg),
        });
    }

    /// <summary>
    /// AUTH-63 (RFC 7009): the client ends one of its own tokens. A refresh token ends its family and their access tokens.
    /// Unknown, or another client's token: 200 too, so the answer tells nothing. Wrong client authentication: 401
    /// <c>invalid_client</c> (RFC 6749 section 5.2).
    /// </summary>
    private static async Task<IResult> RevokeAsync(HttpContext http, OAuthStore store, ISiteDirectory sites, IAccessLog accessLog)
    {
        NoStore(http);
        if (!http.Request.HasFormContentType) return Error("invalid_request", "Send the form as application/x-www-form-urlencoded.");
        var form = await http.Request.ReadFormAsync(http.RequestAborted);
        var (client, _) = await ClientAsync(http, form, store, sites, log: false);
        if (client is null) return BadClient(http);

        BrowserApps.Allow(http, client);
        await accessLog.RecordAsync(AccessActor.User, client.OwnerUserId, http.Connection.RemoteIpAddress, http.Connection.RemotePort,
            http.RequestAborted);
        var token = form["token"].ToString();
        if (token.Length == 0) return Error("invalid_request", "Send the token to end in the form field token.");
        await store.RevokeAsync(token, client.ClientId, http.RequestAborted);
        return Results.Ok();
    }

    private static async Task<IResult> UserInfoAsync(
        HttpContext http, OAuthStore store, OAuthKey key, ISiteDirectory sites, IAccessLog accessLog, IDbContextFactory<IdentityDb> dbFactory,
        IConfiguration configuration)
    {
        NoStore(http);
        var header = http.Request.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : "";
        var row = token.Length == 0 ? null : await store.FindTokenAsync(token, http.RequestAborted);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var user = row is null ? null
            : await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == row.UserId && u.SuspendedAt == null, http.RequestAborted);
        var client = row is null ? null : await OAuthApps.LiveAsync(store, sites, row.ClientId, http.RequestAborted);
        if (row is null || user is null || client is null)
        {
            http.Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
            return Results.Json(new OAuthErrorJson("invalid_token", "The access token is wrong or has ended. Log the person in again."),
                AuthJson.Options, statusCode: StatusCodes.Status401Unauthorized);
        }

        await accessLog.RecordAsync(AccessActor.User, client.OwnerUserId, http.Connection.RemoteIpAddress, http.Connection.RemotePort,
            http.RequestAborted);
        // AUTH-63: the account as it is now: a changed, removed or no longer verified contact shows at once.
        return Results.Json(Claims(key, Issuer(configuration), client, user, row.Scopes, row.Email, row.Phone && client.PhoneAllowed, row.Acr,
            row.AskedAccount),
            AuthJson.Options);
    }

    /// <summary>
    /// AUTH-43, AUTH-61: the client's own user id; the name with <c>profile</c>; the email with <c>email</c> and the user's
    /// tick; the phone with <c>phone</c>, the app's switch and the user's tick. <c>*_verified</c> is true only with Dalan's own
    /// proof (AUTH-48). AUTH-70: the policy claim, always.
    /// </summary>
    public static Dictionary<string, object> Claims(
        OAuthKey key, string issuer, ClientRow client, User user, string scopes, bool email, bool phone, string? acr, string? askedAccount = null)
    {
        var given = scopes.Split(' ');
        var claims = new Dictionary<string, object> { ["sub"] = key.Subject(client.ClientId, user.Id) };
        if (given.Contains(Scopes.Profile))
        {
            claims["name"] = user.DisplayName;
            if (user.Username is { } username) claims["preferred_username"] = username;
        }

        if (email && given.Contains(Scopes.Email) && user.Email is { } address)
        {
            claims["email"] = address;
            claims["email_verified"] = AccountPolicies.EmailOf(user) == ContactState.Verified;
        }

        if (phone && given.Contains(Scopes.Phone) && user.Phone is { } number)
        {
            // E.164, as Dalan keeps it.
            claims["phone_number"] = number;
            claims["phone_number_verified"] = AccountPolicies.PhoneOf(user) == ContactState.Verified;
        }

        claims[PolicyClaim(issuer)] = JsonSerializer.SerializeToElement(Evidence(client, user, acr, askedAccount), AuthJson.Options);
        return claims;
    }

    /// <summary>
    /// AUTH-70: the client's current requirements and whether this account and this login meet them. A login with no known
    /// method policy (a code from before AUTH-68) does not meet one: never guessed.
    /// </summary>
    public static PolicyEvidence Evidence(ClientRow client, User user, string? acr, string? askedAccount = null) => new(
        // AUTH-75: the requirement this login really had: the client's, with what the app asked for.
        AccountPolicies.Effective(client.AccountPolicy, askedAccount) is { } effective ? AccountPolicies.Name(effective) : client.AccountPolicy,
        AccountPolicies.Effective(client.AccountPolicy, askedAccount) is { } account && AccountPolicies.IsMet(account, user),
        client.MethodPolicy,
        client.Methods() is { } needed && MethodPolicies.Parse(acr) is { } met && MethodPolicies.Covers(met, needed),
        AccountPolicies.EmailOf(user) == ContactState.Verified,
        AccountPolicies.PhoneOf(user) == ContactState.Verified);

    /// <summary>AUTH-71: an unknown client and a wrong secret get the same words.</summary>
    private const string BadClient = "Client authentication failed. Check the client_id and client_secret in My apps.";

    /// <summary>
    /// AUTH-42: the client of this call (its site still the owner's) when its secret matches; else null. RFC 6749 section
    /// 2.3.1: Basic auth or the form. AUTH-56: a public app sends only its <c>client_id</c> (PKCE binds its code); a secret
    /// sent for it is refused, so a wrong setup is seen at once.
    /// </summary>
    private static async Task<(ClientRow? Client, string? Problem)> ClientAsync(
        HttpContext http, IFormCollection form, OAuthStore store, ISiteDirectory sites, bool log)
    {
        var (clientId, secret) = ClientOf(http, form);
        if (clientId is null) return (null, "Missing client authentication. Send client_id and, for a confidential app, client_secret.");
        var client = await OAuthApps.LiveAsync(store, sites, clientId, http.RequestAborted);
        if (client is null) return (null, "The client_id is unknown, the client_secret is wrong, or Login with Dalan is off for this app. Check the client_id in My apps and, if needed, make a new secret there and update your server.");
        if (log) SignInFilter.Token(http, client, form);
        if (client.IsPublic) return secret is null ? (client, null) : (null, "Public apps send client_id and no client_secret.");
        if (secret is null) return (null, "Missing client authentication. Send client_secret using Basic or the form.");
        return CryptographicOperations.FixedTimeEquals(OAuthStore.Hash(secret), client.SecretHash)
            ? (client, null) : (null, "The client_id is unknown, the client_secret is wrong, or Login with Dalan is off for this app. Check the client_id in My apps and, if needed, make a new secret there and update your server.");
    }

    /// <summary>RFC 6749 section 2.3.1: Basic auth (each part form-encoded), or client_id and client_secret in the form.</summary>
    private static (string? ClientId, string? Secret) ClientOf(HttpContext http, IFormCollection form)
    {
        var header = http.Request.Headers.Authorization.ToString();
        if (header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var pair = Encoding.UTF8.GetString(Convert.FromBase64String(header[6..].Trim()));
                var colon = pair.IndexOf(':', StringComparison.Ordinal);
                return colon < 0 ? (null, null)
                    : (NullIfEmpty(Uri.UnescapeDataString(pair[..colon])), NullIfEmpty(Uri.UnescapeDataString(pair[(colon + 1)..])));
            }
            catch (FormatException)
            {
                return (null, null);
            }
        }

        return (NullIfEmpty(form["client_id"].ToString()), NullIfEmpty(form["client_secret"].ToString()));
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    /// <summary>
    /// AUTH-66 (RFC 6749 section 5.2): 401 <c>invalid_client</c>, with <c>WWW-Authenticate</c> when the client used Basic auth.
    /// AUTH-77: the token response names the error. Revocation keeps its generic response.
    /// </summary>
    private static IResult BadClient(HttpContext http, string? problem = null)
    {
        if (http.Request.Headers.Authorization.ToString().StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            http.Response.Headers.WWWAuthenticate = "Basic realm=\"dalan\"";
        return Results.Json(new OAuthErrorJson("invalid_client", problem ?? "The client id or the secret is wrong, or Login with Dalan is off for this site."),
            AuthJson.Options, statusCode: StatusCodes.Status401Unauthorized);
    }

    private static IResult BadRefresh() =>
        Error("invalid_grant", "The refresh token is wrong, used, revoked or old, or it is another client's. Log the person in again.");

    private static IResult BadGrant() =>
        Error("invalid_grant", "The code is missing, expired, already used or for another client. Start a new login.");

    private static IResult Error(string code, string message) =>
        Results.Json(new OAuthErrorJson(code, message), AuthJson.Options, statusCode: StatusCodes.Status400BadRequest);

    private static void NoStore(HttpContext http)
    {
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.Pragma = "no-cache";
    }
}

/// <summary>RFC 7636: the verifier is 43 to 128 characters, and its base64url SHA-256 is the challenge.</summary>
internal static class Pkce
{
    public static bool Matches(string verifier, string challenge)
    {
        if (verifier.Length is < 43 or > 128 || !verifier.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_' or '~')) return false;
        var made = System.Buffers.Text.Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(made), Encoding.ASCII.GetBytes(challenge));
    }
}
