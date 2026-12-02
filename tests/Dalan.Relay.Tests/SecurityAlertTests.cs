using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dalan.Relay.Tests;

/// <summary>NTF-15 to NTF-17: Dalan's own security alerts, pushed or else emailed, and the revoke link.</summary>
public class SecurityAlertTests(PostgresServer postgres)
{
    private const string SiteUrl = "https://dalan.test";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private async Task<DalanApp> StartAsync()
    {
        var app = new DalanApp(await postgres.NewDatabaseAsync(), new Dictionary<string, string> { ["Admin:SiteUrl"] = SiteUrl });
        await app.ReadyAsync();
        return app;
    }

    /// <summary>Logs in by an email code on this browser.</summary>
    private static async Task LoginAsync(DalanApp app, HttpClient browser, string email)
    {
        // AUTH-24: the next email code to the same address waits a minute.
        app.Time.Advance(TimeSpan.FromMinutes(2));
        (await DalanApp.AskEmailCodeAsync(browser, email)).EnsureSuccessStatusCode();
        (await browser.PostAsJsonAsync("/api/auth/email/verify", new { email, code = app.Email.Sent[^1].Code, name = "Sara" }, Cancel))
            .EnsureSuccessStatusCode();
    }

    private static async Task<(string Email, string Title, string Link)> NextAlertAsync(DalanApp app, int count = 1)
    {
        for (var i = 0; i < 200 && app.Email.Alerts.Count < count; i++) await Task.Delay(50, Cancel);
        Assert.Equal(count, app.Email.Alerts.Count);
        return app.Email.Alerts[^1];
    }

    /// <summary>AUTH-37: the second factor guards a password, so the user sets one first (and gets that alert).</summary>
    private static async Task SetPasswordAsync(DalanApp app, HttpClient browser)
    {
        (await browser.PostAsJsonAsync("/api/account/password", new { password = "a long new password 1" }, Cancel)).EnsureSuccessStatusCode();
        await NextAlertAsync(app);
    }

    private static string TokenOf(string link) => link[(link.IndexOf('#', StringComparison.Ordinal) + 1)..];

    [Fact]
    [Trait("Rule", "NTF-15")]
    public async Task NTF15_a_password_change_with_no_push_emails_a_revoke_link_and_no_notice()
    {
        await using var app = await StartAsync();
        var browser = app.Browser();
        await LoginAsync(app, browser, "sara@example.com");

        (await browser.PostAsJsonAsync("/api/account/password", new { password = "a long new password 1" }, Cancel)).EnsureSuccessStatusCode();

        var (email, title, link) = await NextAlertAsync(app);
        Assert.Equal("sara@example.com", email);
        Assert.Contains("رمز", title, StringComparison.Ordinal);
        Assert.StartsWith(SiteUrl + "/revoke#", link, StringComparison.Ordinal);
        Assert.True(TokenOf(link).Length >= 43);
        var inbox = await browser.GetFromJsonAsync<JsonElement>("/api/inbox", Cancel);
        Assert.Empty(inbox.GetProperty("notices").EnumerateArray());
        Assert.Empty(app.Sms.Notices);
    }

    [Fact]
    [Trait("Rule", "NTF-15")]
    public async Task NTF15_the_second_factor_on_is_pushed_and_not_emailed()
    {
        var service = new PushTests.FakePushService();
        await using var app = PushTests.App(await postgres.NewDatabaseAsync(), service, PushTests.PushSettings(("Admin:SiteUrl", SiteUrl)));
        await app.ReadyAsync();
        var browser = app.Browser();
        await LoginAsync(app, browser, "sara@example.com");
        await SetPasswordAsync(app, browser);
        using var device = new PushTests.Device { Endpoint = "https://push.test/a" };
        (await browser.PostAsJsonAsync("/api/push/subscribe", device.Json, Cancel)).EnsureSuccessStatusCode();

        await app.TurnOnTotpAsync(browser);

        var payload = JsonElement.Parse(device.Decrypt((await service.NextAsync()).Body));
        Assert.StartsWith("/revoke#", payload.GetProperty("url").GetString(), StringComparison.Ordinal);
        await Task.Delay(300, Cancel);
        Assert.Single(app.Email.Alerts);
    }

    [Fact]
    [Trait("Rule", "NTF-15")]
    public async Task NTF15_the_second_factor_off_sends_an_alert()
    {
        await using var app = await StartAsync();
        var browser = app.Browser();
        await LoginAsync(app, browser, "sara@example.com");
        await SetPasswordAsync(app, browser);
        var (secret, _) = await app.TurnOnTotpAsync(browser);
        Assert.Contains("روشن", (await NextAlertAsync(app, 2)).Title, StringComparison.Ordinal);
        app.Time.Advance(TimeSpan.FromMinutes(1));

        (await browser.PostAsJsonAsync("/api/account/totp/off", new { code = app.TotpCode(secret) }, Cancel)).EnsureSuccessStatusCode();

        Assert.Contains("خاموش", (await NextAlertAsync(app, 3)).Title, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "NTF-17")]
    public async Task NTF17_a_known_browser_sends_nothing_and_a_new_one_sends_an_alert()
    {
        await using var app = await StartAsync();
        var first = app.Browser();
        await LoginAsync(app, first, "sara@example.com");
        (await first.PostAsync("/api/logout", content: null, Cancel)).EnsureSuccessStatusCode();
        await LoginAsync(app, first, "sara@example.com");
        await Task.Delay(300, Cancel);
        Assert.Empty(app.Email.Alerts);

        var other = app.Browser();
        await LoginAsync(app, other, "sara@example.com");

        var (_, title, link) = await NextAlertAsync(app);
        Assert.Contains("دستگاه", title, StringComparison.Ordinal);
        Assert.StartsWith(SiteUrl + "/revoke#", link, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "NTF-16")]
    public async Task NTF16_the_revoke_link_ends_every_session_once()
    {
        await using var app = await StartAsync();
        var first = app.Browser();
        await LoginAsync(app, first, "sara@example.com");
        var other = app.Browser();
        await LoginAsync(app, other, "sara@example.com");
        var token = TokenOf((await NextAlertAsync(app)).Link);

        var stranger = app.Browser();
        var revoked = await stranger.PostAsJsonAsync("/api/auth/revoke", new { token }, Cancel);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Equal(2, (await revoked.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("ended").GetInt32());
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.PostAsync("/api/auth/refresh", content: null, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.PostAsync("/api/auth/refresh", content: null, Cancel)).StatusCode);

        var again = await stranger.PostAsJsonAsync("/api/auth/revoke", new { token }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("bad_link", (await again.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("error").GetString());
    }

    [Fact]
    [Trait("Rule", "NTF-16")]
    public async Task NTF16_an_old_revoke_link_does_not_work()
    {
        await using var app = await StartAsync();
        var browser = app.Browser();
        await LoginAsync(app, browser, "sara@example.com");
        (await browser.PostAsJsonAsync("/api/account/password", new { password = "a long new password 1" }, Cancel)).EnsureSuccessStatusCode();
        var token = TokenOf((await NextAlertAsync(app)).Link);

        app.Time.Advance(TimeSpan.FromHours(73));

        var answer = await app.Browser().PostAsJsonAsync("/api/auth/revoke", new { token }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    }
}
