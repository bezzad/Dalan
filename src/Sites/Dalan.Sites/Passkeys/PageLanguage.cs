using Microsoft.AspNetCore.Http;

namespace Dalan.Sites.Passkeys;

/// <summary>
/// SITE-75: the language of a passkey page: "lang" of the link, else the one kept on this host, else the browser's first language.
/// Only the exact values "fa" and "en" count. The cookie's path is Dalan's own, so a browser never sends it to the site; "__Host-"
/// would need the path "/".
/// </summary>
internal static class PageLanguage
{
    /// <summary>The start of the name of such a cookie; the proxy drops it, as the "__Host-dalan_" ones.</summary>
    public const string CookiePrefix = "__Secure-dalan_";
    public const string Cookie = CookiePrefix + "lang";

    /// <summary>"fa" or "en"; anything else is null.</summary>
    public static string? Known(string? value) => value is "fa" or "en" ? value : null;

    public static string? Kept(HttpContext http) => Known(http.Request.Cookies[Cookie]);

    private static string? Asked(HttpContext http) => Known(http.Request.Query["lang"].ToString());

    public static bool English(HttpContext http) => (Asked(http) ?? Kept(http)) is { } known
        ? known == "en"
        : Proxy.SitePages.EnglishFirst(http.Request.Headers.AcceptLanguage.ToString());

    /// <summary>Keeps the language the address asks for, if any.</summary>
    public static void Keep(HttpContext http, int days)
    {
        if (Asked(http) is not { } language) return;
        http.Response.Cookies.Append(Cookie, language, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = Login.LoginGate.Prefix,
            MaxAge = TimeSpan.FromDays(days),
        });
    }
}
