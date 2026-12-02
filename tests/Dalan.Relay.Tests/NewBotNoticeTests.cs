using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>REL-59: every admin hears of each new bot at once: a notice in the inbox (NTF-12) and its push (NTF-13).</summary>
public class NewBotNoticeTests(PostgresServer postgres)
{
    private const string AdminPhone = "09129990001";
    private const string SecondAdminPhone = "09129990002";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static async Task<JsonElement[]> NoticesAsync(HttpClient browser) =>
        [.. (await browser.GetFromJsonAsync<JsonElement>("/api/inbox", Cancel)).GetProperty("notices").EnumerateArray()];

    private static async Task<(HttpClient Browser, long UserId)> BuilderAsync(DalanApp app, HttpClient admin, string name)
    {
        var (browser, userId) = await app.LoginAsync(name);
        (await admin.PostAsJsonAsync($"/api/admin/users/{userId}/builder", new { approve = true }, Cancel)).EnsureSuccessStatusCode();
        return (browser, userId);
    }

    private static Task<HttpResponseMessage> CreateAsync(HttpClient browser, string username) =>
        browser.PostAsJsonAsync("/api/builder/bots", new { username, name = "Weather" }, Cancel);

    [Fact]
    [Trait("Rule", "REL-59")]
    public async Task REL59_a_new_bot_tells_every_admin()
    {
        await using var app = await RelayApp.StartAsync(postgres, ("Identity:AdminPhones", $"{AdminPhone},{SecondAdminPhone}"));
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        var (second, _) = await app.LoginAsync("Second", SecondAdminPhone);
        var (builder, userId) = await BuilderAsync(app, admin, "Ali");

        var created = await CreateAsync(builder, "weather_bot");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var botId = (await created.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetInt64();
        foreach (var browser in new[] { admin, second })
        {
            var notice = Assert.Single(await NoticesAsync(browser));
            Assert.Contains("@weather_bot", notice.GetProperty("title").GetString(), StringComparison.Ordinal);
            var text = notice.GetProperty("text").GetString();
            Assert.Contains("Weather", text, StringComparison.Ordinal);
            Assert.Contains("Ali", text, StringComparison.Ordinal);
            Assert.Contains(userId.ToString(CultureInfo.InvariantCulture), text, StringComparison.Ordinal);
            Assert.Equal($"/dashboard/admin/bots/{botId}", notice.GetProperty("link").GetString());
        }

        Assert.Empty(await NoticesAsync(builder));
    }

    [Fact]
    [Trait("Rule", "REL-59")]
    public async Task REL59_a_refused_bot_adds_nothing()
    {
        await using var app = await RelayApp.StartAsync(postgres, ("Identity:AdminPhones", AdminPhone));
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        var (builder, _) = await BuilderAsync(app, admin, "Ali");
        (await CreateAsync(builder, "weather_bot")).EnsureSuccessStatusCode();

        var taken = await CreateAsync(builder, "weather_bot");
        var bad = await CreateAsync(builder, "x");

        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Single(await NoticesAsync(admin));
    }

    [Fact]
    [Trait("Rule", "REL-59")]
    public async Task REL59_the_admin_gets_a_push_at_once()
    {
        var service = new PushTests.FakePushService();
        await using var app = PushTests.App(await postgres.NewDatabaseAsync(), service,
            PushTests.PushSettings(("Identity:AdminPhones", AdminPhone)));
        await app.ReadyAsync();
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        using var device = new PushTests.Device { Endpoint = "https://push.test/admin" };
        (await admin.PostAsJsonAsync("/api/push/subscribe", device.Json, Cancel)).EnsureSuccessStatusCode();
        var (builder, _) = await BuilderAsync(app, admin, "Ali");

        var created = await CreateAsync(builder, "weather_bot");

        var botId = (await created.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetInt64();
        // m115: the admin's own security notice (the second factor turned on) may come first; the bot's notice follows.
        var payload = JsonElement.Parse(device.Decrypt((await service.NextAsync()).Body));
        for (var i = 0; i < 3 && !payload.GetProperty("title").GetString()!.Contains("@weather_bot", StringComparison.Ordinal); i++)
            payload = JsonElement.Parse(device.Decrypt((await service.NextAsync()).Body));
        Assert.Contains("@weather_bot", payload.GetProperty("title").GetString(), StringComparison.Ordinal);
        Assert.Equal($"/dashboard/admin/bots/{botId}", payload.GetProperty("url").GetString());
    }
}
