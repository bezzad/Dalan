using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dalan.Identity.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Login;

/// <summary>
/// The login of one visitor on one site, inside the login cookie. <see cref="Expires"/> is Unix milliseconds.
/// SITE-37: a passkey visit gets one too (never in a cookie), with <see cref="AuthTime"/>, the passkey check's time.
/// </summary>
internal sealed record LoginTicket(string Site, string Subject, string Name, long Expires, long? AuthTime = null);

/// <summary>
/// What waits in the state cookie while the visitor is on Dalan's login page. <see cref="Purpose"/>: null for the login of
/// SITE-26, <see cref="LoginGate.AddPasskey"/> for "Add this device" (SITE-39).
/// </summary>
internal sealed record StateTicket(string Site, string State, string Verifier, string Return, long Expires, string? Purpose = null);

/// <summary>
/// SITE-26: the login on the proxy. The proxy is Dalan's own client of the site (AUTH-41 with PKCE, no secret: it swaps the code
/// inside the process through <see cref="IProxyLogin"/>). Both cookies are host-only (the "__Host-" prefix), HttpOnly, Secure,
/// SameSite=Lax, and protected (encrypted and signed) by ASP.NET Core Data Protection, with the site name and the end time inside.
/// </summary>
internal sealed class LoginGate(
    IDataProtectionProvider protection, IProxyLogin proxyLogin, IOptionsMonitor<SitesOptions> options, IConfiguration configuration,
    TimeProvider time)
{
    public const string Cookie = "__Host-dalan_login";
    public const string StateCookie = "__Host-dalan_login_state";

    /// <summary>The proxy's own paths on every site host. They never reach the site.</summary>
    public const string Prefix = "/.dalan";

    public const string CallbackPath = "/.dalan/callback";

    /// <summary>SITE-39: the purpose of a login that only proves the owner, to add a passkey.</summary>
    public const string AddPasskey = "passkey";

    private readonly IDataProtector _login = protection.CreateProtector("Sites.Login");
    private readonly IDataProtector _state = protection.CreateProtector("Sites.LoginState");

    /// <summary>The visitor's login on this site, or null.</summary>
    public LoginTicket? Read(HttpContext http, string site)
    {
        var ticket = Unprotect<LoginTicket>(_login, http.Request.Cookies[Cookie]);
        return ticket is not null && ticket.Site == site && ticket.Expires > time.GetUtcNow().ToUnixTimeMilliseconds() ? ticket : null;
    }

    /// <summary>
    /// Sends the visitor to Dalan's authorize step, and keeps the state, the PKCE verifier and the path to come back to: the
    /// current one, or <paramref name="back"/> (SITE-39, with <paramref name="purpose"/>).
    /// </summary>
    public void Challenge(HttpContext http, string site, string? purpose = null, string? back = null)
    {
        var settings = options.CurrentValue;
        var state = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var verifier = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var lifetime = TimeSpan.FromMinutes(settings.LoginStateMinutes);
        var ticket = new StateTicket(site, state, verifier, LocalPath(back ?? (http.Request.Path.Value ?? "/") + http.Request.QueryString),
            time.GetUtcNow().Add(lifetime).ToUnixTimeMilliseconds(), purpose);
        http.Response.Cookies.Append(StateCookie, Protect(_state, ticket), CookieOptions(lifetime));

        var issuer = (configuration["Admin:SiteUrl"] ?? "").TrimEnd('/');
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Redirect(QueryHelpers.AddQueryString($"{issuer}/oauth/authorize", new Dictionary<string, string?>
        {
            ["response_type"] = "code",
            ["client_id"] = site,
            ["redirect_uri"] = ReturnTo(http, settings),
            ["scope"] = "openid profile",
            ["state"] = state,
            ["code_challenge"] = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = "S256",
        }));
    }

    /// <summary>
    /// The way back from Dalan: checks the state, swaps the code and sets the login cookie. Returns the path to go to, or the
    /// error code of the page to show.
    /// </summary>
    public async Task<(string? Return, string? Error)> CallbackAsync(HttpContext http, string site)
    {
        var (ticket, user, error) = await RedeemAsync(http, site, purpose: null);
        if (error is not null) return (null, error);

        var lifetime = TimeSpan.FromHours(options.CurrentValue.LoginCookieHours);
        var login = new LoginTicket(site, user!.Subject, user.Name, time.GetUtcNow().Add(lifetime).ToUnixTimeMilliseconds());
        http.Response.Cookies.Append(Cookie, Protect(_login, login), CookieOptions(lifetime));
        return (ticket!.Return, null);
    }

    /// <summary>
    /// The way back from Dalan for a login of this <paramref name="purpose"/>: checks the state and swaps the code. Sets no
    /// cookie. Returns the waiting ticket and the user, or the error code of the page to show.
    /// </summary>
    public async Task<(StateTicket? Ticket, ProxyLoginUser? User, string? Error)> RedeemAsync(HttpContext http, string site, string? purpose)
    {
        var settings = options.CurrentValue;
        var ticket = Unprotect<StateTicket>(_state, http.Request.Cookies[StateCookie]);
        http.Response.Cookies.Delete(StateCookie, CookieOptions(lifetime: null));
        var query = http.Request.Query;
        if (ticket is null || ticket.Site != site || ticket.Purpose != purpose || ticket.Expires <= time.GetUtcNow().ToUnixTimeMilliseconds()
            || !Same(ticket.State, query["state"].ToString()))
        {
            return (null, null, "login_failed");
        }

        if (query["error"].ToString() == "access_denied") return (null, null, "login_denied");
        var user = await proxyLogin.RedeemAsync(site, query["code"].ToString(), ticket.Verifier, ReturnTo(http, settings),
            http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        return user is null ? (null, null, "login_failed") : (ticket, user, null);
    }

    /// <summary>
    /// SITE-51: the way back is on the host the visitor opened: "name.(sites domain)" or an active own domain (only those reach
    /// the proxy), so the cookies stay on that host. Identity checks it again (AUTH-40, AUTH-55).
    /// </summary>
    private static string ReturnTo(HttpContext http, SitesOptions settings) =>
        $"{settings.Scheme}://{(http.Request.Host.Value ?? "").ToLowerInvariant()}{CallbackPath}";

    /// <summary>Only a path of this host: one that does not start with "/", or "//host" or "/\host", becomes "/".</summary>
    public static string LocalPath(string? path) =>
        string.IsNullOrEmpty(path) || path[0] != '/' || path.StartsWith("//", StringComparison.Ordinal) || path.StartsWith("/\\", StringComparison.Ordinal)
            ? "/"
            : path;

    public static void Logout(HttpContext http) => http.Response.Cookies.Delete(Cookie, CookieOptions(lifetime: null));

    private static CookieOptions CookieOptions(TimeSpan? lifetime) => new()
    {
        HttpOnly = true,
        Secure = true,
        // Lax: the way back from Dalan is a navigation from another site.
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = lifetime,
    };

    private static bool Same(string expected, string given) =>
        given.Length > 0 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(given));

    private static string Protect<T>(IDataProtector protector, T value) =>
        protector.Protect(JsonSerializer.Serialize(value, SitesJson.Options));

    private static T? Unprotect<T>(IDataProtector protector, string? text) where T : class
    {
        if (string.IsNullOrEmpty(text)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(protector.Unprotect(text), SitesJson.Options);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or JsonException)
        {
            return null;
        }
    }
}
