using System.Collections.Frozen;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dalan.Host;

/// <summary>
/// CLI-203 and ADM-35: what a search engine or a link preview reads with no script. The app is one HTML file, so each public page gets
/// its own Persian title, description, address and picture here. The list is client/src/heads.ts, which the client build writes to heads.json.
/// </summary>
public static class PageHeads
{
    private const string PlainTitle = "<title>دالان</title>";
    private const string AppIcon = "/icons/icon-512.png";

    /// <summary>One public page. <paramref name="Image"/>: a file of this site, or null for the app icon.</summary>
    internal sealed record Head(string Path, string Title, string Description, string? Image);

    private static readonly FrozenDictionary<string, Head> Heads = Read();

    private static FrozenDictionary<string, Head> Read()
    {
        using var file = ClientApp.Files.GetFileInfo("heads.json").CreateReadStream();
        using var json = JsonDocument.Parse(file);
        return json.RootElement.EnumerateObject().ToFrozenDictionary(page => page.Name, page => new Head(
            page.Name,
            page.Value.GetProperty("title").GetString()!,
            page.Value.GetProperty("description").GetString()!,
            page.Value.TryGetProperty("image", out var image) ? image.GetString() : null), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The head of a public page, or null for any other address.</summary>
    internal static Head? For(string? path) => Heads.GetValueOrDefault(path is { Length: > 1 } ? path.TrimEnd('/') : "/");

    /// <summary>The page with its own head. Without a site address only the title and description change.</summary>
    internal static string Apply(string page, Head head, string? siteUrl)
    {
        var title = WebUtility.HtmlEncode(head.Title);
        var description = WebUtility.HtmlEncode(head.Description);
        var tags = new StringBuilder($"<title>{title}</title>");
        if (siteUrl?.TrimEnd('/') is { Length: > 0 } site)
        {
            var address = WebUtility.HtmlEncode(site + head.Path);
            var image = WebUtility.HtmlEncode(site + (head.Image ?? AppIcon));
            tags.Append($"""

                  <link rel="canonical" href="{address}">
                  <meta property="og:type" content="website">
                  <meta property="og:site_name" content="دالان">
                  <meta property="og:title" content="{title}">
                  <meta property="og:description" content="{description}">
                  <meta property="og:url" content="{address}">
                  <meta property="og:image" content="{image}">
                  <meta name="twitter:card" content="{(head.Image is null ? "summary" : "summary_large_image")}">
                """);
            // CLI-199: the console is a program a person installs; the other pages are plain pages.
            if (head.Path == "/console") tags.Append($"\n  <script type=\"application/ld+json\">{Product(head, site)}</script>");
        }

        var start = page.IndexOf("<meta name=\"description\"", StringComparison.Ordinal);
        var end = page.IndexOf('>', start) + 1;
        return string.Concat(page.AsSpan(0, start), $"<meta name=\"description\" content=\"{description}\">", page.AsSpan(end))
            .Replace(PlainTitle, tags.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Structured data of Dalan Console. The JSON writer escapes &lt; and &amp;, so the text cannot end the script element.</summary>
    private static string Product(Head head, string site) => new JsonObject
    {
        ["@context"] = "https://schema.org",
        ["@type"] = "SoftwareApplication",
        ["name"] = "Dalan Console",
        ["alternateName"] = "کنسول دالان",
        ["description"] = head.Description,
        ["url"] = site + head.Path,
        ["image"] = site + head.Image,
        ["applicationCategory"] = "DeveloperApplication",
        ["operatingSystem"] = "Linux, macOS, Windows",
    }.ToJsonString();

    /// <summary>ADM-35: the sitemap and robots.txt, with the site address of the moment.</summary>
    public static void MapSearchFiles(this WebApplication app)
    {
        app.MapGet("/sitemap.xml", (IConfiguration configuration) =>
        {
            var site = Site(configuration);
            var pages = Heads.Values.Select(head => head.Path).Order(StringComparer.Ordinal)
                .Select(path => $"  <url><loc>{WebUtility.HtmlEncode(site + path)}</loc></url>\n");
            return Results.Text($"""
                <?xml version="1.0" encoding="utf-8"?>
                <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
                {string.Concat(pages)}</urlset>

                """, "application/xml; charset=utf-8");
        });

        app.MapGet("/robots.txt", (IConfiguration configuration) => Results.Text(
            $"User-agent: *\nDisallow: /dashboard\nDisallow: /api/\nDisallow: /oauth/\n\nSitemap: {Site(configuration)}/sitemap.xml\n",
            "text/plain; charset=utf-8"));
    }

    private static string Site(IConfiguration configuration) => (configuration["Admin:SiteUrl"] ?? "").TrimEnd('/');
}
