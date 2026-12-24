using System.Net;
using Dalan.Sites.Demos;
using Dalan.Sites.Login;
using Dalan.Sites.Names;
using Dalan.Sites.Passkeys;
using Dalan.Sites.Traffic;
using Dalan.Sites.Tunnel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Proxy;

/// <summary>
/// SITE-08 to SITE-12: a visitor request to "name.(sites domain)", or to an active own domain of the site (SITE-49), goes through
/// the site's session and back.
/// </summary>
internal sealed class SiteProxy(
    TunnelHub hub, SiteBook book, DemoBook demos, IOptionsMonitor<SitesOptions> options, TimeProvider time, IConfiguration configuration,
    SiteLogins logins, LoginGate gate, PasskeyGate passkeys, SiteTraffic traffic)
{
    /// <summary>SITE-26: who the visitor is, for the site. Only the proxy sets them; a visitor's own are always dropped.</summary>
    public const string UserHeader = "X-Dalan-User";

    public const string NameHeader = "X-Dalan-Name";

    /// <summary>SITE-37: a passkey visit: the time of the owner's passkey check, Unix seconds.</summary>
    public const string AuthTimeHeader = "X-Dalan-Auth-Time";

    /// <summary>SITE-26, SITE-29: every cookie of the proxy (login, passkey and their states) starts so; none reaches the site.</summary>
    private const string OwnCookiePrefix = "__Host-dalan_";

    /// <summary>Headers of one connection only; they never pass a proxy (RFC 9110 section 7.6.1).</summary>
    private static readonly HashSet<string> HopByHop = new(StringComparer.OrdinalIgnoreCase)
    {
        "Connection", "Keep-Alive", "Transfer-Encoding", "Upgrade", "TE", "Trailer", "Proxy-Connection",
        "Proxy-Authenticate", "Proxy-Authorization", "Content-Length", "Host",
    };

    /// <summary>
    /// The site name when the host is "name.(sites domain)"; empty for a deeper name under the sites domain;
    /// null when it is not a site host (also the sites domain itself, so "localhost" stays Dalan in local work).
    /// </summary>
    public static string? SiteOf(HostString host, SitesOptions settings)
    {
        if (settings.Domain.Length == 0) return null;
        var name = host.Host.ToLowerInvariant();
        var suffix = "." + SitesOptions.HostOnly(settings.Domain).ToLowerInvariant();
        if (!name.EndsWith(suffix, StringComparison.Ordinal)) return null;
        var label = name[..^suffix.Length];
        return label.Contains('.', StringComparison.Ordinal) ? "" : label;
    }

    /// <summary>SITE-18: true when the host is the demo host and demos are on.</summary>
    public static bool IsDemoHost(HostString host, SitesOptions settings) =>
        settings.DemoHost.Length > 0 && string.Equals(host.Host, SitesOptions.HostOnly(settings.DemoHost), StringComparison.OrdinalIgnoreCase);

    public async Task HandleAsync(HttpContext http, string site)
    {
        // SITE-52: a passkey belongs to the sites domain (SITE-30), so a passkey site on an own domain goes to its Dalan address.
        if (site.Length > 0 && logins.Of(site) is { Mode: LoginMode.Passkey } && SiteOf(http.Request.Host, options.CurrentValue) is null)
        {
            http.Response.Headers.CacheControl = "no-store";
            http.Response.Redirect(options.CurrentValue.UrlOf(site) + http.Request.Path.ToUriComponent() + http.Request.QueryString.ToUriComponent(),
                permanent: false, preserveMethod: true);
            return;
        }

        // SITE-26: the proxy's own paths, on every site host, never reach the site.
        if (site.Length > 0 && http.Request.Path.StartsWithSegments(LoginGate.Prefix, out var own))
        {
            await OwnPathAsync(http, site, own);
            return;
        }

        LoginTicket? login = null;
        // SITE-29: only the owner, with a passkey; nothing reaches the site before the gate says yes.
        // SITE-37: the site then learns who: the owner, as Dalan's login would say, and when the passkey was checked.
        if (site.Length > 0 && logins.Of(site) is { Mode: LoginMode.Passkey } owner)
        {
            if (await passkeys.AllowAsync(http, site, owner) is not { } pass) return;
            login = passkeys.Visitor(site, pass);
        }
        else if (site.Length > 0 && logins.IsOn(site) && (login = gate.Read(http, site)) is null)
        {
            // A page load goes to Dalan's login; any other call cannot follow a login page, so it gets a JSON 401 (SITE-66).
            if (AsksForPage(http.Request)) gate.Challenge(http, site);
            else await LoginRequiredAsync(http);
            return;
        }

        var session = site.Length == 0 ? null : hub.Find(site);
        if (session is null)
        {
            var known = site.Length > 0 && await book.ExistsAsync(site, http.RequestAborted);
            await PageAsync(http, known ? StatusCodes.Status502BadGateway : StatusCodes.Status404NotFound,
                known ? "site_offline" : "site_not_found");
            return;
        }

        await RelayAsync(http, session, site, http.Request.Path, null, login);
    }

    /// <summary>
    /// SITE-26: "/.dalan/callback" ends a login and goes back to the page it started on; "/.dalan/logout" ends it.
    /// SITE-29 to SITE-31: "/.dalan/passkey" and below are the passkey pages and calls.
    /// </summary>
    private async Task OwnPathAsync(HttpContext http, string site, PathString own)
    {
        if (own.StartsWithSegments("/passkey", out var rest))
        {
            await passkeys.HandleAsync(http, site, rest);
            return;
        }

        // SITE-39: on a site in mode passkey the way back from Dalan only adds a passkey of the owner's.
        if (own == "/callback" && logins.Of(site) is { Mode: LoginMode.Passkey } owner)
        {
            await passkeys.AddCallbackAsync(http, site, owner);
            return;
        }

        if (own == "/callback" && logins.IsOn(site))
        {
            var (back, error) = await gate.CallbackAsync(http, site);
            if (error is not null)
            {
                await PageAsync(http, error == "login_denied" ? StatusCodes.Status403Forbidden : StatusCodes.Status400BadRequest, error);
                return;
            }

            http.Response.Headers.CacheControl = "no-store";
            http.Response.Redirect(back!);
            return;
        }

        // SITE-66: the address a JSON 401 names: it starts the login and comes back to the path in "r" (a path of this host only).
        if (own == "/login" && logins.IsOn(site) && (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method)))
        {
            gate.Challenge(http, site, back: LoginGate.LocalPath(http.Request.Query["r"].ToString()));
            return;
        }

        if (own == "/logout")
        {
            LoginGate.Logout(http);
            PasskeyGate.Logout(http);
            await PageAsync(http, StatusCodes.Status200OK, "logged_out");
            return;
        }

        await PageAsync(http, StatusCodes.Status404NotFound, "site_not_found");
    }

    /// <summary>
    /// SITE-19 and SITE-20: "/id/rest" goes to the demo as "/rest" and sets the cookie; with the cookie any other path goes
    /// to the demo unchanged; a demo that ended answers 410; anything else the 404 page.
    /// </summary>
    public async Task HandleDemoAsync(HttpContext http)
    {
        var settings = options.CurrentValue;
        var path = http.Request.Path;
        if (Downloads.AgentDownloads.OnSitesRoot(path, settings) is { } download)
        {
            await download.ExecuteAsync(http); // AGT-29: the install, before any demo.
            return;
        }

        var (id, rest) = SplitDemoPath(path, settings.DemoIdLength);
        var fromAddress = id is not null && await demos.FindAsync(id, http.RequestAborted) is not null;
        if (!fromAddress)
        {
            id = http.Request.Cookies[DemoCookie];
            rest = path.Value ?? "/";
        }

        var demo = string.IsNullOrEmpty(id) ? null : await demos.FindAsync(id, http.RequestAborted);
        var siteUrl = configuration["Admin:SiteUrl"]?.TrimEnd('/');
        if (demo is null && path == "/" && !string.IsNullOrEmpty(siteUrl))
        {
            http.Response.Redirect($"{siteUrl}/"); // SITE-21: the bare demo host goes to Dalan.
            return;
        }

        if (demo is null)
        {
            await PageAsync(http, StatusCodes.Status404NotFound, "demo_not_found");
            return;
        }

        var key = DemoKey(demo.Id);
        if (!demo.IsLive(time.GetUtcNow()))
        {
            hub.Drop(key); // SITE-20: its tunnel stops carrying requests.
            await PageAsync(http, StatusCodes.Status410Gone, "demo_ended");
            return;
        }

        if (fromAddress && rest.Length == 0)
        {
            http.Response.Redirect($"/{demo.Id}/{http.Request.QueryString}");
            return;
        }

        if (hub.Find(key) is not { } session)
        {
            await PageAsync(http, StatusCodes.Status502BadGateway, "site_offline");
            return;
        }

        var cookie = fromAddress ? $"{DemoCookie}={demo.Id}; Path=/; Secure; HttpOnly; SameSite=Lax" : null;
        await RelayAsync(http, session, key, rest, cookie, login: null);
    }

    /// <summary>The demo key in the hub, and in <c>TunnelRequest.Site</c>.</summary>
    public static string DemoKey(string id) => "demo:" + id;

    private const string DemoCookie = "dalan_demo";

    /// <summary>"/id/rest" gives (id, "/rest"); "/id" gives (id, ""); a first part that cannot be an id gives (null, "").</summary>
    private static (string? Id, string Tail) SplitDemoPath(PathString path, int idLength)
    {
        var text = path.Value ?? "";
        if (text.Length < idLength + 1 || text[0] != '/') return (null, "");
        var end = idLength + 1;
        if (text.Length > end && text[end] != '/') return (null, "");
        foreach (var c in text.AsSpan(1, idLength))
            if (c is not (>= 'a' and <= 'z') and not (>= '0' and <= '9')) return (null, "");
        return (text[1..end], text[end..]);
    }

    private async Task RelayAsync(HttpContext http, TunnelSession session, string site, PathString path, string? cookie, LoginTicket? login)
    {
        var settings = options.CurrentValue;
        var address = http.Connection.RemoteIpAddress;
        try
        {
            // SITE-12: a place first, so a burst waits in line without holding its bodies in memory.
            if (!await hub.EnterAsync(address, http.RequestAborted))
            {
                await PageAsync(http, StatusCodes.Status429TooManyRequests, "too_many_requests");
                return;
            }
        }
        catch (OperationCanceledException)
        {
            return; // The visitor left while waiting.
        }

        var started = time.GetTimestamp();
        try
        {
            var body = await ReadBodyAsync(http, settings.MaxBodyBytes);
            if (body is null)
            {
                await PageAsync(http, StatusCodes.Status413PayloadTooLarge, "request_too_large");
                return;
            }

            await ForwardAsync(http, session, site, path, cookie, body, settings, login);
        }
        finally
        {
            hub.Leave(address);
            // SITE-27: the owner's "Inspect traffic"; a demo has no owner page.
            if (!site.StartsWith("demo:", StringComparison.Ordinal))
                traffic.Add(site, time.GetUtcNow(), address is null ? "" : Text(address), http.Request.Method, path.Value ?? "/",
                    http.Response.StatusCode, (int)time.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private async Task ForwardAsync(
        HttpContext http, TunnelSession session, string site, PathString path, string? cookie, byte[] body, SitesOptions settings,
        LoginTicket? login)
    {
        var (id, answer) = hub.Send(session, new TunnelRequestDraft(
            site, http.Request.Method, path + http.Request.QueryString, RequestHeaders(http, login), Base64(body)));
        TunnelResponse? response;
        try
        {
            // SITE-10: the time is for the first message; a stream that started may run longer.
            response = await answer.WaitAsync(TimeSpan.FromSeconds(settings.RequestTimeoutSeconds), time, http.RequestAborted);
        }
        catch (TimeoutException)
        {
            await PageAsync(http, StatusCodes.Status504GatewayTimeout, "site_timeout");
            return;
        }
        catch (OperationCanceledException)
        {
            return; // The visitor left.
        }
        finally
        {
            TunnelHub.Forget(session, id);
        }

        if (response is null)
        {
            await PageAsync(http, StatusCodes.Status502BadGateway, "site_offline");
            return;
        }

        try
        {
            var bytes = Decode(response.Body);
            if (bytes is null || bytes.Length > settings.MaxBodyBytes || response.Status is < 100 or > 599)
            {
                await PageAsync(http, StatusCodes.Status502BadGateway, "bad_answer");
                return;
            }

            http.Response.StatusCode = response.Status;
            if (cookie is not null) http.Response.Headers.Append("Set-Cookie", cookie);
            foreach (var (name, values) in response.Headers ?? [])
                if (!HopByHop.Contains(name) && values is not null) http.Response.Headers.Append(name, values);

            // SITE-08: these answers have no body, whatever the app sent.
            var hasBody = !HttpMethods.IsHead(http.Request.Method) && response.Status is >= 200 and not 204 and not 304;
            if (!response.More)
            {
                if (!hasBody) return;
                http.Response.ContentLength = bytes.Length;
                await http.Response.Body.WriteAsync(bytes, http.RequestAborted);
                return;
            }

            await StreamAsync(http, session, id, bytes, hasBody, settings);
        }
        finally
        {
            // Nothing more of this answer is wanted; a stream still running is told to stop.
            if (response.More) TunnelHub.EndStream(session, id, cancel: TunnelHub.StreamOf(session, id) is not null);
        }
    }

    /// <summary>
    /// SITE-22: writes each part to the visitor as it comes. A stream that stops in the middle (the session ended, too many
    /// parts, over <see cref="SitesOptions.MaxAnswerMb"/>) breaks the visitor's connection, so a short answer never looks whole.
    /// </summary>
    private static async Task StreamAsync(HttpContext http, TunnelSession session, long id, byte[] first, bool hasBody, SitesOptions settings)
    {
        if (TunnelHub.StreamOf(session, id) is not { } stream)
        {
            http.Abort();
            return;
        }

        http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        if (hasBody && first.Length > 0) await http.Response.Body.WriteAsync(first, http.RequestAborted);
        await http.Response.Body.FlushAsync(http.RequestAborted);
        long total = first.Length;
        try
        {
            await foreach (var part in stream.Parts.ReadAllAsync(http.RequestAborted))
            {
                var written = false;
                try
                {
                    total += part.Bytes.Length;
                    if (total > settings.MaxAnswerBytes) break;
                    if (hasBody && part.Bytes.Length > 0)
                    {
                        await http.Response.Body.WriteAsync(part.Bytes, http.RequestAborted);
                        await http.Response.Body.FlushAsync(http.RequestAborted);
                    }

                    written = true;
                }
                finally
                {
                    // A POST that waits for this part must not wait for ever.
                    if (!written) part.Written?.TrySetResult(false);
                }

                TunnelHub.Written(session, id, part);
                if (part.Last)
                {
                    TunnelHub.EndStream(session, id, cancel: false);
                    return;
                }
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException)
        {
            return; // The visitor left; the caller tells the agent to stop.
        }

        http.Abort();
    }

    /// <summary>
    /// SITE-08: the visitor's headers, without hop-by-hop and forwarded ones; then the real address, scheme and host.
    /// SITE-26, SITE-37: never the visitor's own X-Dalan-User, X-Dalan-Name or X-Dalan-Auth-Time, nor the proxy's cookies; then
    /// the login, when there is one.
    /// The name is percent-encoded UTF-8, because a header carries only ASCII.
    /// </summary>
    private static Dictionary<string, string[]> RequestHeaders(HttpContext http, LoginTicket? login)
    {
        var headers = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        // "Connection" may name more headers of this connection only.
        var named = http.Request.Headers.Connection.SelectMany(value => (value ?? "").Split(',', StringSplitOptions.TrimEntries))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, values) in http.Request.Headers)
        {
            if (HopByHop.Contains(name) || named.Contains(name) || name.StartsWith("X-Forwarded-", StringComparison.OrdinalIgnoreCase)
                || name.Equals(UserHeader, StringComparison.OrdinalIgnoreCase) || name.Equals(NameHeader, StringComparison.OrdinalIgnoreCase)
                || name.Equals(AuthTimeHeader, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            headers[name] = [.. values.OfType<string>()];
        }

        if (headers.TryGetValue("Cookie", out var cookies))
        {
            var kept = cookies.SelectMany(line => line.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                .Where(pair => !pair.StartsWith(OwnCookiePrefix, StringComparison.Ordinal)
                    && !pair.StartsWith(PageLanguage.CookiePrefix, StringComparison.Ordinal))
                .ToArray();
            if (kept.Length == 0) headers.Remove("Cookie");
            else headers["Cookie"] = [string.Join("; ", kept)];
        }

        if (login is not null)
        {
            headers[UserHeader] = [login.Subject];
            headers[NameHeader] = [Uri.EscapeDataString(login.Name)];
            if (login.AuthTime is { } checkedAt)
                headers[AuthTimeHeader] = [(checkedAt / 1000).ToString(System.Globalization.CultureInfo.InvariantCulture)];
        }

        if (http.Connection.RemoteIpAddress is { } address) headers["X-Forwarded-For"] = [Text(address)];
        headers["X-Forwarded-Proto"] = [http.Request.Scheme];
        headers["X-Forwarded-Host"] = [http.Request.Host.Value ?? ""];
        return headers;
    }

    private static string Text(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();

    /// <summary>SITE-11: the body, or null when it is over the limit.</summary>
    private static async Task<byte[]?> ReadBodyAsync(HttpContext http, long max)
    {
        if (http.Request.ContentLength > max) return null;
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size) size.MaxRequestBodySize = max + 1;

        using var memory = new MemoryStream();
        var buffer = new byte[64 * 1024];
        try
        {
            int read;
            while ((read = await http.Request.Body.ReadAsync(buffer, http.RequestAborted)) > 0)
            {
                if (memory.Length + read > max) return null;
                memory.Write(buffer, 0, read);
            }
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return null;
        }

        return memory.ToArray();
    }

    private static string? Base64(byte[] body) => body.Length == 0 ? null : Convert.ToBase64String(body);

    private static byte[]? Decode(string? body)
    {
        if (body is null) return [];
        try
        {
            return Convert.FromBase64String(body);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// SITE-66: a browser that opens a page (GET or HEAD whose Accept names text/html, or has no Accept). A script's call
    /// (Accept: application/json or */*, or any other method) cannot follow a login page.
    /// </summary>
    internal static bool AsksForPage(HttpRequest request)
    {
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)) return false;
        if (request.Headers["Sec-Fetch-Dest"] == "empty") return false;
        if (request.Headers.Accept.Count == 0) return true;
        return request.GetTypedHeaders().Accept?.Any(type => type.Quality != 0
            && string.Equals(type.MediaType.Value, "text/html", StringComparison.OrdinalIgnoreCase)) == true;
    }

    /// <summary>SITE-66: 401 as JSON, with the address that starts the login and comes back to this path.</summary>
    private Task LoginRequiredAsync(HttpContext http)
    {
        var host = (http.Request.Host.Value ?? "").ToLowerInvariant();
        var back = Uri.EscapeDataString(http.Request.Path.ToUriComponent() + http.Request.QueryString.ToUriComponent());
        var loginUrl = $"{options.CurrentValue.Scheme}://{host}{LoginGate.Prefix}/login?r={back}";
        http.Response.StatusCode = StatusCodes.Status401Unauthorized;
        http.Response.Headers["Dalan-Error"] = "login_required";
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.WWWAuthenticate = "Dalan realm=\"site\"";
        return http.Response.WriteAsJsonAsync(new LoginRequiredJson("login_required",
            "Log in with Dalan first: open login_url in a browser, then call again with its cookie.", loginUrl), http.RequestAborted);
    }

    /// <summary>SITE-09 to SITE-12: Dalan's own short page. The code is also in the header "Dalan-Error".</summary>
    private static Task PageAsync(HttpContext http, int status, string code)
    {
        http.Response.StatusCode = status;
        http.Response.Headers["Dalan-Error"] = code;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.ContentType = "text/html; charset=utf-8";
        return http.Response.WriteAsync(SitePages.Render(code, http.Request.Headers.AcceptLanguage.ToString()), http.RequestAborted);
    }
}

/// <summary>SITE-66: the body of a JSON 401 behind the proxy login.</summary>
internal sealed record LoginRequiredJson(
    [property: System.Text.Json.Serialization.JsonPropertyName("error")] string Error,
    [property: System.Text.Json.Serialization.JsonPropertyName("message")] string Message,
    [property: System.Text.Json.Serialization.JsonPropertyName("login_url")] string LoginUrl);
