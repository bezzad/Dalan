using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Dalan.Identity.OAuth;

/// <summary>
/// AUTH-72: a public app that runs in the browser (a single-page app, PKCE, no secret) calls the token and revoke doors from its
/// own origin. The browser lets it read the answer only for an origin of one of the app's return addresses; the discovery
/// and the keys are public for every origin. No cookie is ever allowed (no <c>Access-Control-Allow-Credentials</c>), and a
/// confidential client gets no CORS answer: its secret must stay on its server.
/// </summary>
internal static class BrowserApps
{
    public static void AllowAny(HttpContext http) => http.Response.Headers.AccessControlAllowOrigin = "*";

    public static void Allow(HttpContext http, ClientRow client)
    {
        if (client is not { IsApp: true, IsPublic: true }) return;
        var origin = http.Request.Headers.Origin.ToString();
        http.Response.Headers.Append(HeaderNames.Vary, HeaderNames.Origin);
        if (origin.Length > 0 && client.RedirectUris.Any(address => SameOrigin(address, origin)))
            http.Response.Headers.AccessControlAllowOrigin = origin;
    }

    /// <summary>The origin of a return address; a loopback <c>http</c> one on any port (RFC 8252 7.3, as AUTH-56).</summary>
    private static bool SameOrigin(string address, string origin)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var registered) || !Uri.TryCreate(origin, UriKind.Absolute, out var asked)
            || asked.UserInfo.Length > 0 || !string.Equals(asked.GetLeftPart(UriPartial.Authority), origin, StringComparison.Ordinal))
        {
            return false;
        }

        if (registered.Scheme != asked.Scheme || !string.Equals(registered.Host, asked.Host, StringComparison.OrdinalIgnoreCase)) return false;
        return registered.Port == asked.Port || (registered.Scheme == Uri.UriSchemeHttp && registered.IsLoopback);
    }
}
