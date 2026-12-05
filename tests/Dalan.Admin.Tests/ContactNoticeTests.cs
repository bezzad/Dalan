using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Admin.Tests;

/// <summary>ADM-34: every admin hears of each contact message: a notice in the inbox (NTF-12), pushed or sent by SMS (NTF-13).</summary>
public class ContactNoticeTests(PostgresServer postgres)
{
    private const string SecondAdminPhone = "09129990002";

    private static Task<HttpResponseMessage> SendAsync(HttpClient browser, string email, string text) =>
        browser.PostAsJsonAsync("/api/contact", new { email, text }, AdminApp.Cancel);

    private static async Task<JsonElement[]> NoticesAsync(HttpClient browser) =>
        [.. (await browser.GetFromJsonAsync<JsonElement>("/api/inbox", AdminApp.Cancel)).GetProperty("notices").EnumerateArray()];

    [Fact]
    [Trait("Rule", "ADM-34")]
    public async Task ADM34_a_visitor_message_tells_every_admin()
    {
        await using var app = await AdminApp.StartAsync(postgres,
            ("Identity:AdminPhones", $"{AdminApp.AdminPhone},{SecondAdminPhone}"), ("Admin:ContactNoticeLength", "10"));
        var (admin, _) = await app.AdminAsync();
        var (second, _) = await app.LoginAsync("Second", SecondAdminPhone);

        using var message = await SupportGuestTests.SendGuestAsync(app, DalanApp.From(app.Browser(), "203.0.113.9:40000"), "ali@example.com", "How much is it?");
        var id = (await message.JsonAsync()).GetProperty("id").GetInt64();

        foreach (var browser in new[] { admin, second })
        {
            var notice = Assert.Single(await NoticesAsync(browser));
            Assert.Contains("ali@example.com", notice.GetProperty("title").GetString(), StringComparison.Ordinal);
            var text = notice.GetProperty("text").GetString();
            Assert.Contains("How much i", text, StringComparison.Ordinal);
            Assert.DoesNotContain("How much is", text, StringComparison.Ordinal);
            Assert.Equal($"/dashboard/admin/messages/{id}", notice.GetProperty("link").GetString());
        }
    }

    [Fact]
    [Trait("Rule", "ADM-34")]
    public async Task ADM34_a_user_message_names_the_user()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        var (sara, saraId) = await app.LoginAsync("Sara");

        (await SendAsync(DalanApp.From(sara, "203.0.113.20:41000"), "sara@example.com", "Hi")).EnsureSuccessStatusCode();

        var text = Assert.Single(await NoticesAsync(admin)).GetProperty("text").GetString();
        Assert.Contains("Sara", text, StringComparison.Ordinal);
        Assert.Contains(saraId.ToString(CultureInfo.InvariantCulture), text, StringComparison.Ordinal);
        Assert.Contains("Hi", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "ADM-34")]
    public async Task ADM34_a_refused_message_adds_nothing()
    {
        await using var app = await AdminApp.StartAsync(postgres, ("Admin:ContactPerAddressPerDay", "1"));
        var (admin, _) = await app.AdminAsync();
        var visitor = DalanApp.From(app.Browser(), "203.0.113.9:40000");
        (await SupportGuestTests.SendGuestAsync(app, visitor, "ali@example.com", "Hi")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.BadRequest, (await SupportGuestTests.SendGuestAsync(app, visitor, "bad", "Hi")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SupportGuestTests.SendGuestAsync(app, visitor, "ali@example.com", " ")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SupportGuestTests.SendGuestAsync(app, visitor, "ali@example.com", "Again")).StatusCode);

        Assert.Single(await NoticesAsync(admin));
    }
}
