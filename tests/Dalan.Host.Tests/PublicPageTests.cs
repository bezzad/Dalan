using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Dalan.Testing;

namespace Dalan.Host.Tests;

/// <summary>What a search engine or a link preview reads, with no script: the head of each public page, the sitemap and robots.txt.</summary>
public partial class PublicPageTests(PostgresServer postgres)
{
    private const string Site = "https://mysite.example";

    private static readonly string[] Pages = ["/", "/console", "/showcase", "/guide", "/guide/bot", "/guide/site", "/guide/domain",
        "/guide/console", "/guide/login", "/faq", "/about", "/contact", "/privacy", "/changelog"];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private async Task<DalanApp> StartAsync(string site = Site)
    {
        var app = new DalanApp(await postgres.NewDatabaseAsync(), new Dictionary<string, string> { ["Admin:SiteUrl"] = site });
        await app.ReadyAsync();
        return app;
    }

    [GeneratedRegex("<title>([^<]*)</title>")]
    private static partial Regex Title { get; }

    private static string Meta(string html, string name) =>
        Regex.Match(html, $"<meta (?:name|property)=\"{Regex.Escape(name)}\" content=\"([^\"]*)\">").Groups[1].Value;

    [Fact]
    [Trait("Rule", "CLI-199")]
    [Trait("Rule", "CLI-203")]
    public async Task CLI203_the_console_page_has_its_own_head()
    {
        await using var app = await StartAsync();
        var client = app.CreateClient();

        using var response = await client.GetAsync("/console", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        var html = await response.Content.ReadAsStringAsync(Cancel);

        Assert.Contains("کنسول دالان", WebUtility.HtmlDecode(Title.Match(html).Groups[1].Value), StringComparison.Ordinal);
        Assert.Contains($"<link rel=\"canonical\" href=\"{Site}/console\">", html, StringComparison.Ordinal);
        Assert.Equal($"{Site}/console", Meta(html, "og:url"));
        Assert.Equal(Meta(html, "description"), Meta(html, "og:description"));
        Assert.StartsWith(Site + "/console-shots/", Meta(html, "og:image"), StringComparison.Ordinal);
        using var picture = await client.GetAsync(Meta(html, "og:image")[Site.Length..], Cancel);
        Assert.Equal("image/webp", picture.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"@type\":\"SoftwareApplication\"", html, StringComparison.Ordinal);
        Assert.Contains("""src="/main.js""", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "CLI-203")]
    public async Task CLI203_no_two_public_pages_share_a_title_or_a_description()
    {
        await using var app = await StartAsync();
        var client = app.CreateClient();
        var titles = new HashSet<string>();
        var descriptions = new HashSet<string>();

        foreach (var path in Pages)
        {
            var html = await client.GetStringAsync(path, Cancel);
            Assert.True(titles.Add(Title.Match(html).Groups[1].Value), $"{path} has the title of another page");
            Assert.NotEqual("", Meta(html, "description"));
            Assert.True(descriptions.Add(Meta(html, "description")), $"{path} has the description of another page");
            Assert.Contains($"<link rel=\"canonical\" href=\"{Site}{path}\">", html, StringComparison.Ordinal);
            Assert.StartsWith(Site + "/", Meta(html, "og:image"), StringComparison.Ordinal);
        }
    }

    [Theory]
    [Trait("Rule", "CLI-203")]
    [InlineData("/dashboard")]
    [InlineData("/@ArcaneBot")]
    [InlineData("/privacy-preferences")]
    public async Task CLI203_other_pages_keep_the_plain_title(string path)
    {
        await using var app = await StartAsync();

        var html = await app.CreateClient().GetStringAsync(path, Cancel);

        Assert.Contains("<title>دالان</title>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("rel=\"canonical\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "ADM-35")]
    public async Task ADM35_the_sitemap_lists_the_public_pages_only()
    {
        await using var app = await StartAsync();

        using var response = await app.CreateClient().GetAsync("/sitemap.xml", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/xml", response.Content.Headers.ContentType?.MediaType);
        XNamespace map = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var found = XDocument.Parse(await response.Content.ReadAsStringAsync(Cancel)).Root!.Elements(map + "url").Select(url => url.Element(map + "loc")!.Value);
        Assert.Equal(Pages.Select(path => Site + path).Order(StringComparer.Ordinal), found.Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Rule", "ADM-35")]
    public async Task ADM35_robots_names_the_sitemap_and_keeps_private_parts_out()
    {
        await using var app = await StartAsync("https://other.example/");

        using var response = await app.CreateClient().GetAsync("/robots.txt", Cancel);
        var text = await response.Content.ReadAsStringAsync(Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Sitemap: https://other.example/sitemap.xml", text, StringComparison.Ordinal);
        foreach (var part in new[] { "/dashboard", "/api/", "/oauth/" }) Assert.Contains($"Disallow: {part}\n", text, StringComparison.Ordinal);
    }
}
