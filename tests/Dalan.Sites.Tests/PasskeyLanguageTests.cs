using System.Net;
using System.Text.RegularExpressions;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>SITE-75: each passkey page is in one language: the link's, else the one kept on the host, else the browser's.</summary>
public partial class PasskeyTests
{
    private const string LanguageCookie = "__Secure-dalan_lang";

    /// <summary>English texts of the pages and of their scripts; none may be in a Persian answer.</summary>
    private static readonly string[] EnglishTexts =
    [
        "Add a passkey for this device", "Make the passkey", "Name of this device", "Log in with your passkey", "Log in with Dalan", "Try again",
        "A new device?", "On Windows pick", "Too many tries", "Cancelled, or it took", "It did not work", "This link was used", "Tap the button",
        "Add a device", "Approve the computer", "New code", "Copy link", "The link is copied", "Type the six-digit", "Time is up",
        "Confirm the bot", "Confirming the bot", "This check was used", "Switch to",
    ];

    private static Task<HttpResponseMessage> OpenAsync(HttpClient visitor, string path, string? acceptLanguage = null, string? cookie = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (acceptLanguage is not null) request.Headers.Add("Accept-Language", acceptLanguage);
        if (cookie is not null) request.Headers.Add("Cookie", cookie);
        return visitor.SendAsync(request, Cancel);
    }

    private static async Task<string> LanguageOfAsync(HttpClient visitor, string path, string? acceptLanguage = null, string? cookie = null)
    {
        var page = await OpenAsync(visitor, path, acceptLanguage, cookie);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        return Regex.Match(await page.Content.ReadAsStringAsync(Cancel), "<html lang=\"([a-z]+)\"").Groups[1].Value;
    }

    /// <summary>A visitor that keeps no cookie, so each test sends the one it means.</summary>
    private static HttpClient Bare(DalanApp app) =>
        app.CreateClient(new() { BaseAddress = new Uri(Vault), AllowAutoRedirect = false, HandleCookies = false });

    private static string? LanguageCookieOf(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies.SingleOrDefault(c => c.StartsWith(LanguageCookie + "=", StringComparison.Ordinal)) : null;

    private static void AssertOneLanguage(string html, bool english)
    {
        Assert.Contains(english ? "<html lang=\"en\" dir=\"ltr\">" : "<html lang=\"fa\" dir=\"rtl\">", html);
        if (english)
        {
            Assert.DoesNotMatch(@"[\u0600-\u06FF]|\\u06", html);
            return;
        }

        foreach (var text in EnglishTexts) Assert.DoesNotContain(text, html, StringComparison.Ordinal);
        // What a person reads or hears: only names in <bdi> may be Latin, so the punctuation beside them stays in place.
        var body = Regex.Replace(html[html.IndexOf("<body", StringComparison.Ordinal)..], "<script.*?</script>|<bdi\\b[^>]*>.*?</bdi>", "", RegexOptions.Singleline);
        Assert.DoesNotMatch("[A-Za-z]", WebUtility.HtmlDecode(Regex.Replace(body, "<[^>]*>", "")));
        foreach (Match label in Regex.Matches(body, "(?:aria-label|title|placeholder)=\"([^\"]*)\""))
            Assert.DoesNotMatch("[A-Za-z]", label.Groups[1].Value.Replace("QR", "", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Rule", "SITE-75")]
    [Trait("Rule", "SITE-59")]
    public async Task SITE75_every_passkey_page_is_in_one_language_only()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        // The login page before the first passkey has "Log in with Dalan"; after it, the new-device line.
        foreach (var language in (string[])["en-US,en;q=0.9", "fa-IR,fa;q=0.9"])
            AssertOneLanguage(await (await OpenAsync(app.Visitor("vault"), "/.dalan/passkey?r=%2Fnotes", language)).Content.ReadAsStringAsync(Cancel), language[0] == 'e');

        var (phone, passkey) = await RegisteredAsync(app, owner);
        foreach (var language in (string[])["en-US,en;q=0.9", "fa-IR,fa;q=0.9"])
        {
            foreach (var path in (string[])["", "?fresh=1", "/register", "/device?r=%2F", "/bot"])
            {
                var page = await OpenAsync(phone, "/.dalan/passkey" + path, language);
                Assert.Equal(HttpStatusCode.OK, page.StatusCode);
                var html = await page.Content.ReadAsStringAsync(Cancel);
                AssertOneLanguage(html, language[0] == 'e');
                Assert.Matches("<button id=\"language\"[^>]*class=\"round\"[^>]*title=\"[^\"]+\"[^>]*aria-label=\"[^\"]+\"", html);
            }
        }

        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-75")]
    public async Task SITE75_the_links_language_wins_over_the_kept_one_and_that_over_the_browsers()
    {
        await using var app = await StartAsync(postgres);
        await OwnerAsync(app);
        var visitor = app.Visitor("vault");

        // With nothing chosen, the browser's first language, as before: English, else Persian.
        Assert.Equal("en", await LanguageOfAsync(visitor, "/.dalan/passkey/register", "en-US,fa;q=0.5"));
        Assert.Equal("fa", await LanguageOfAsync(visitor, "/.dalan/passkey/register", "fa,en;q=0.5"));
        Assert.Equal("fa", await LanguageOfAsync(visitor, "/.dalan/passkey/register", "de"));
        Assert.Equal("fa", await LanguageOfAsync(visitor, "/.dalan/passkey/register"));

        var chosen = await OpenAsync(visitor, "/.dalan/passkey?r=%2Fnotes&lang=fa", "en");
        Assert.Contains("<html lang=\"fa\" dir=\"rtl\">", await chosen.Content.ReadAsStringAsync(Cancel));
        var kept = LanguageCookieOf(chosen);
        Assert.NotNull(kept);
        Assert.StartsWith(LanguageCookie + "=fa;", kept);
        Assert.Contains("path=/.dalan;", kept + ";", StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", kept, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", kept, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", kept, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"max-age={400 * 86400}", kept, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", kept, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("fa", await LanguageOfAsync(visitor, "/.dalan/passkey", "en"));
        Assert.Equal("en", await LanguageOfAsync(visitor, "/.dalan/passkey?lang=en", "fa"));
        Assert.Equal("en", await LanguageOfAsync(visitor, "/.dalan/passkey", "fa"));
    }

    [Theory]
    [InlineData("lang=FA")]
    [InlineData("lang=de")]
    [InlineData("lang=")]
    [InlineData("lang=fa&lang=fa")]
    [InlineData("lang=fa%22%3E%3Cscript%3E")]
    [Trait("Rule", "SITE-75")]
    public async Task SITE75_any_other_value_is_ignored(string query)
    {
        await using var app = await StartAsync(postgres);
        await OwnerAsync(app);

        var page = await OpenAsync(Bare(app), "/.dalan/passkey?" + query, "en", $"{LanguageCookie}=FA");

        Assert.Contains("<html lang=\"en\" dir=\"ltr\">", await page.Content.ReadAsStringAsync(Cancel));
        Assert.Null(LanguageCookieOf(page));
    }

    [Fact]
    [Trait("Rule", "SITE-75")]
    public async Task SITE75_open_keeps_the_language_and_goes_to_the_site_which_never_gets_the_cookie()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (phone, passkey) = await RegisteredAsync(app, owner);

        var open = await phone.GetAsync("/.dalan/passkey/open?lang=fa", Cancel);
        Assert.Equal(HttpStatusCode.Redirect, open.StatusCode);
        Assert.Equal("/", open.Headers.Location!.OriginalString);
        Assert.StartsWith(LanguageCookie + "=fa;", LanguageCookieOf(open));
        Assert.Equal("fa", await LanguageOfAsync(phone, "/.dalan/passkey", "en"));

        // Even a browser that sends it everywhere: the proxy drops it, and keeps the site's own cookies.
        var page = phone.SendAsync(new HttpRequestMessage(HttpMethod.Get, "/") { Headers = { { "Cookie", $"{LanguageCookie}=fa; theirs=1" } } }, Cancel);
        var request = Assert.Single(await owner.Agent.PollAsync(owner.Session));
        await owner.Agent.AnswerAsync(owner.Session, request.GetProperty("id").GetInt64(), 200, "ok");
        await page;
        var headers = request.GetProperty("headers").GetRawText();
        Assert.Contains("theirs=1", headers);
        Assert.DoesNotContain("dalan_lang", headers);
        passkey.Dispose();
    }

    [Theory]
    [InlineData(null, "fa")]
    [InlineData("en", "en")]
    [Trait("Rule", "SITE-75")]
    [Trait("Rule", "SITE-39")]
    public async Task SITE75_the_way_back_from_dalans_login_brings_the_language_unless_the_host_keeps_one(string? kept, string expected)
    {
        await using var app = await StartAsync(postgres, ("Admin:SiteUrl", Issuer));
        var owner = await OwnerAsync(app);
        var (answer, visitor, _) = await AddThisDeviceAsync(app, owner.Builder);
        if (kept is not null) await visitor.GetAsync("/.dalan/passkey?lang=" + kept, Cancel);

        var back = new Uri((await JsonOf(answer)).GetProperty("redirect").GetString()!);
        var callback = await visitor.GetAsync(back.PathAndQuery + "&lang=fa", Cancel);

        var register = callback.Headers.Location!.OriginalString;
        Assert.StartsWith("/.dalan/passkey/register?r=%2Fnotes#", register);
        Assert.Equal(expected, await LanguageOfAsync(visitor, register[..register.IndexOf('#')], "en"));
        // The one-time link still works.
        using var passkey = new SoftAuthenticator();
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(visitor, passkey, register[(register.IndexOf('#') + 1)..])).StatusCode);
    }

    [Fact]
    [Trait("Rule", "SITE-75")]
    [Trait("Rule", "SITE-61")]
    public async Task SITE75_the_link_for_another_device_carries_the_language_and_is_one_link()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (phone, passkey) = await RegisteredAsync(app, owner);

        var asked = await JsonOf(await PostAsync(phone, "/.dalan/passkey/device", new { lang = "fa" }));
        var bad = await JsonOf(await PostAsync(phone, "/.dalan/passkey/device", new { lang = "FA" }));
        await phone.GetAsync("/.dalan/passkey/device?lang=en", Cancel);
        var kept = await JsonOf(await PostAsync(phone, "/.dalan/passkey/device", new { }));

        var url = asked.GetProperty("url").GetString()!;
        Assert.StartsWith($"{Vault}/.dalan/passkey/register?lang=fa#", url);
        Assert.StartsWith($"{Vault}/.dalan/passkey/register#", bad.GetProperty("url").GetString());
        Assert.StartsWith($"{Vault}/.dalan/passkey/register?lang=en#", kept.GetProperty("url").GetString());
        // The same one-time link in both languages, for the page's language button.
        var links = asked.GetProperty("links");
        Assert.Equal(url, links.GetProperty("fa").GetProperty("url").GetString());
        Assert.Equal(url.Replace("lang=fa", "lang=en", StringComparison.Ordinal), links.GetProperty("en").GetProperty("url").GetString());
        Assert.StartsWith("<svg", links.GetProperty("en").GetProperty("svg").GetString()!.TrimStart());
        Assert.Equal(3, await AuditCountAsync(app, "site.passkey.link") - 1);
        using var desktop = new SoftAuthenticator();
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(app.Visitor("vault", "5.6.7.9:2"), desktop, url[(url.IndexOf('#') + 1)..])).StatusCode);
        passkey.Dispose();
    }
}
