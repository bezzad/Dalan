using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;

namespace Dalan.Host;

/// <summary>
/// CLI-01 and CLI-02: serves the PWA. Its built files (client/dist) are embedded in this assembly,
/// so the release stays one executable.
/// </summary>
public static class ClientApp
{
    private const string NoCache = "no-cache";

    internal static readonly ManifestEmbeddedFileProvider Files = new(typeof(ClientApp).Assembly, "wwwroot");

    /// <summary>Scripts, styles, font, icons, manifest and service worker.</summary>
    public static void UseClientFiles(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.Use(async (http, next) =>
            {
                if (http.Request.Path.Equals("/design-system.js", StringComparison.OrdinalIgnoreCase))
                    http.Response.StatusCode = StatusCodes.Status404NotFound;
                else await next(http);
            });
        }

        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = Files,
            // The browser checks ETag on every visit. The gallery entry is development-only.
            OnPrepareResponse = context =>
            {
                var headers = context.Context.Response.Headers;
                headers.CacheControl = context.File.Name == "design-system.js" ? "no-store" : NoCache;
                // CLI-216: only this static file may compile TinyASR. The page keeps SEC-04.
                if (context.File.Name == "speech-worker.js")
                    headers.ContentSecurityPolicy = "default-src 'none'; script-src 'wasm-unsafe-eval'; connect-src 'self'; frame-ancestors 'none'";
            },
        });
    }

    /// <summary>The page itself (CLI-51: one address per screen). Only these addresses exist; any other unknown path is a real 404.</summary>
    public static void MapClientPage(this WebApplication app)
    {
        if (app.Environment.IsDevelopment()) app.MapGet("/design-system", DesignSystem);
        foreach (var path in (string[])["/", "/console", "/chats", "/bots", "/bots/new", "/bots/{username}", "/account", "/account/profile", "/account/security", "/account/notifications", "/account/preferences", "/account/builder", "/account/keys", "/admin", "/apps", "/privacy", "/privacy-preferences", "/faq", "/about", "/contact", "/changelog", "/showcase", "/guide", "/guide/bot", "/guide/site", "/guide/domain", "/guide/console", "/guide/login",
            // AUTH-41: the login and consent screen of "Login with Dalan"; the page posts its query to POST /oauth/authorize.
            "/oauth/authorize", "/@{username}",
            // AUTH-64: the logout page of "Login with Dalan"; it posts its query to POST /oauth/logout.
            "/oauth/logout",
            // CLI-119, AUTH-49: the page of the email proof link.
            "/verify-email", "/support", "/support/{id:long}", "/support/verify",
            // CLI-160, NTF-16: the page of a security alert's revoke link.
            "/revoke",
            // CLI-81: the dashboard; the client decides what each address under it shows, and says "Not found" itself.
            "/dashboard", "/dashboard/{**rest}"])
            app.MapGet(path, Page).DisableRateLimiting();
    }

    private static IResult DesignSystem(HttpContext http)
    {
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers["X-Robots-Tag"] = "noindex";
        using var reader = new StreamReader(Files.GetFileInfo("index.html").CreateReadStream());
        var page = reader.ReadToEnd().Replace(
            """<script type="module" src="/main.js"></script>""",
            """<meta name="dalan-design-system" content="development"><script type="module" src="/design-system.js"></script>""",
            StringComparison.Ordinal);
        return Results.Text(page, "text/html; charset=utf-8");
    }

    private const string MainManifest = "href=\"/manifest.webmanifest\"";
    private const string MainIcon = "href=\"/icons/icon.svg\" type=\"image/svg+xml\"";
    private const string MainAppleIcon = "href=\"/icons/icon-192.png\"";

    private static IResult Page(HttpContext http, IConfiguration configuration)
    {
        http.Response.Headers.CacheControl = NoCache;

        // REL-54: a bot's page links that bot's manifest and icon, so Install, "Create shortcut" and "Add to Home Screen" there make the bot's app. Usernames are only
        // letters, digits and _, so the value can go into the page as it is.
        if (http.Request.RouteValues["username"] is string username && http.Request.Path.StartsWithSegments("/@" + username)
            && username.Length <= 64 && username.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
        {
            using var reader = new StreamReader(Files.GetFileInfo("index.html").CreateReadStream());
            var page = reader.ReadToEnd()
                .Replace(MainManifest, $"href=\"/@{username}/manifest.webmanifest\"", StringComparison.Ordinal)
                .Replace(MainIcon, $"href=\"/@{username}/icon\"", StringComparison.Ordinal)
                .Replace(MainAppleIcon, $"href=\"/@{username}/icon\"", StringComparison.Ordinal);
            return Results.Text(page, "text/html; charset=utf-8");
        }

        // CLI-203: a public page has its own title, description and address in the source.
        if (PageHeads.For(http.Request.Path) is { } head)
        {
            using var reader = new StreamReader(Files.GetFileInfo("index.html").CreateReadStream());
            return Results.Text(PageHeads.Apply(reader.ReadToEnd(), head, configuration["Admin:SiteUrl"]), "text/html; charset=utf-8");
        }

        return Results.Stream(Files.GetFileInfo("index.html").CreateReadStream(), "text/html; charset=utf-8");
    }
}
