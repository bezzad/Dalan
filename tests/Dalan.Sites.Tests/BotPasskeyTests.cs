using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Notification.Contracts;
using Dalan.Sites.Contracts;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>
/// REL-69 to REL-72, SITE-64, SITE-65: Login with Passkey for a private bot. The check runs on the owner's console site with the
/// owner's own passkeys and comes back to Dalan with a one-time code.
/// </summary>
public class BotPasskeyTests(PostgresServer postgres)
{
    private const string Issuer = "https://dalanet.ir";
    private const string Vault = $"https://vault.{Domain}";

    /// <summary>The owner with the console site "vault" in mode passkey, a passkey on it (the browser <see cref="Site"/>), and a private bot.</summary>
    private sealed record World(DalanApp App, HttpClient Builder, long UserId, HttpClient Site, SoftAuthenticator Passkey, long BotId, string Token, Pushes Pushes)
        : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    /// <summary>Every push that Relay asks for, in place of the real Web Push.</summary>
    private sealed class Pushes : IWebPush
    {
        public ConcurrentQueue<(long UserId, PushNote Note)> Sent { get; } = new();

        public string? PublicKey => "test";

        public Task<SubscribeResult> SubscribeAsync(long userId, PushDevice device, CancellationToken cancellationToken) =>
            Task.FromResult(SubscribeResult.Saved);

        public Task UnsubscribeAsync(long userId, string endpoint, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task MoveAsync(long fromUserId, long intoUserId, CancellationToken cancellationToken) => Task.CompletedTask;

        public void Send(long userId, PushNote note) => Sent.Enqueue((userId, note));
    }

    private async Task<World> StartAsync(bool passkeySite = true, bool isPrivate = true)
    {
        var pushes = new Pushes();
        var app = await SitesApp.StartAsync(postgres, services => services.Replace(ServiceDescriptor.Singleton<IWebPush>(pushes)),
            ("Admin:SiteUrl", Issuer));
        var (builder, userId, key) = await app.BuilderAsync();
        var agent = app.Agent(key);
        await agent.SessionAsync(["vault", "notes"]);
        HttpClient site = app.Visitor("vault");
        var passkey = new SoftAuthenticator();
        if (passkeySite)
        {
            var siteId = (await builder.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites").EnumerateArray()
                .Single(s => s.GetProperty("name").GetString() == "vault").GetProperty("id").GetInt64();
            (await builder.PutAsJsonAsync($"/api/sites/{siteId}/login", new { mode = "passkey" }, Cancel)).EnsureSuccessStatusCode();
            var link = await builder.PostAsJsonAsync("/api/sites/passkeys/links", new { site = "vault" }, Cancel);
            Assert.Equal(HttpStatusCode.Created, link.StatusCode);
            var url = (await JsonOf(link)).GetProperty("url").GetString()!;
            var token = url[(url.IndexOf('#') + 1)..];
            var options = await PostAsync(site, "/.dalan/passkey/register/options", new { token });
            var credential = passkey.Create(await JsonOf(options), Vault);
            Assert.Equal(HttpStatusCode.OK, (await PostAsync(site, "/.dalan/passkey/register", new { token, name = "iPhone", credential, @return = "/" })).StatusCode);
        }

        var made = await builder.PostAsJsonAsync("/api/builder/bots", new { username = "homebot", name = "Home" }, Cancel);
        made.EnsureSuccessStatusCode();
        var bot = await JsonOf(made);
        var botId = bot.GetProperty("id").GetInt64();
        if (isPrivate)
            (await builder.PutAsJsonAsync($"/api/builder/bots/{botId}/visibility", new { @private = true }, Cancel)).EnsureSuccessStatusCode();
        return new World(app, builder, userId, site, passkey, botId, bot.GetProperty("token").GetString()!, pushes);
    }

    private static async Task<JsonElement> JsonOf(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);

    private static async Task<string?> ErrorOf(HttpResponseMessage response) => (await JsonOf(response)).GetProperty("error").GetString();

    /// <summary>The site page's own POST: JSON with the site's Origin.</summary>
    private static Task<HttpResponseMessage> PostAsync(HttpClient visitor, string path, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("Origin", Vault);
        return visitor.SendAsync(request, Cancel);
    }

    /// <summary>REL-72: starts a check; returns the token after "#" of the address on the console site.</summary>
    private static async Task<string> StartCheckAsync(World world, string purpose, long? botId = null)
    {
        var response = await world.Builder.PostAsJsonAsync($"/api/bots/{botId ?? world.BotId}/passkey/check", new { @for = purpose }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var url = (await JsonOf(response)).GetProperty("url").GetString()!;
        Assert.StartsWith($"{Vault}/.dalan/passkey/bot#", url);
        return url[(url.IndexOf('#') + 1)..];
    }

    /// <summary>SITE-65: the page on the console site posts the token; the answer goes back to Dalan with the code.</summary>
    private static Task<HttpResponseMessage> ConfirmAsync(World world, string token, HttpClient? site = null) =>
        PostAsync(site ?? world.Site, "/.dalan/passkey/bot", new { token });

    /// <summary>A whole check: returns the one-time code, after asserting the address it goes back to.</summary>
    private static async Task<string> CodeAsync(World world, string purpose, string? token = null)
    {
        var answer = await ConfirmAsync(world, token ?? await StartCheckAsync(world, purpose));
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var url = new Uri((await JsonOf(answer)).GetProperty("url").GetString()!);
        var back = purpose == "chat" ? "/@homebot" : "/dashboard/bots/homebot";
        Assert.Equal(Issuer + back, url.GetLeftPart(UriPartial.Query));
        var fragment = url.Fragment.Split('=', 2);
        Assert.Equal("#passkey", fragment[0]);
        return fragment[1];
    }

    // The dashboard reads the builder list on every reload.
    private static async Task<bool> SwitchOnPageAsync(World world)
    {
        var list = await world.Builder.GetFromJsonAsync<JsonElement>("/api/builder/bots", Cancel);
        var bot = list.GetProperty("bots").EnumerateArray().Single(b => b.GetProperty("id").GetInt64() == world.BotId);
        Assert.False(bot.TryGetProperty("recovery_codes", out _));
        return bot.GetProperty("passkey").GetBoolean();
    }

    private static Task<HttpResponseMessage> SwitchAsync(World world, object body) =>
        world.Builder.PutAsJsonAsync($"/api/bots/{world.BotId}/passkey", body, Cancel);

    private static async Task<string[]> TurnOnAsync(World world)
    {
        var on = await SwitchAsync(world, new { on = true, code = await CodeAsync(world, "settings") });
        Assert.Equal(HttpStatusCode.OK, on.StatusCode);
        var body = await JsonOf(on);
        Assert.True(body.GetProperty("bot").GetProperty("passkey").GetBoolean());
        return [.. body.GetProperty("recovery_codes").EnumerateArray().Select(c => c.GetString()!)];
    }

    private static Task<HttpResponseMessage> UnlockAsync(HttpClient browser, long botId, string code) =>
        browser.PostAsJsonAsync($"/api/bots/{botId}/passkey/unlock", new { code }, Cancel);

    private static Task<long> AuditCountAsync(DalanApp app, string action) =>
        PostgresServer.ScalarAsync<long>(app.ConnectionString, $"SELECT count(*) FROM admin.audit_log WHERE action = '{action}'");

    /// <summary>The calls of a chat that the lock closes (REL-70).</summary>
    private static async Task<HttpResponseMessage[]> ChatCallsAsync(HttpClient browser, long botId) =>
    [
        await browser.GetAsync($"/api/bots/{botId}/messages", Cancel),
        await browser.PostAsJsonAsync($"/api/bots/{botId}/messages", new { text = "hi" }, Cancel),
        await browser.GetAsync($"/api/bots/{botId}/qr", Cancel),
        await browser.GetAsync($"/api/bots/{botId}/commands", Cancel),
        await browser.GetAsync($"/api/bots/{botId}/status", Cancel),
        await browser.GetAsync($"/api/bots/{botId}/button-icons", Cancel),
    ];

    [Fact]
    [Trait("Rule", "REL-69")]
    public async Task REL69_an_existing_bot_keeps_its_old_behaviour()
    {
        await using var world = await StartAsync();

        var bot = await world.Builder.GetFromJsonAsync<JsonElement>($"/api/builder/bots/{world.BotId}", Cancel);
        Assert.False(bot.GetProperty("passkey").GetBoolean());
        Assert.Equal(0L, await PostgresServer.ScalarAsync<long>(world.App.ConnectionString, "SELECT count(*) FROM relay.bots WHERE passkey"));
        foreach (var response in await ChatCallsAsync(world.Builder, world.BotId))
            Assert.True(response.IsSuccessStatusCode, response.RequestMessage!.RequestUri!.ToString());
        var found = await world.Builder.GetFromJsonAsync<JsonElement>("/api/bots/by-username/homebot", Cancel);
        Assert.True(found.TryGetProperty("started", out _));
        Assert.False(found.TryGetProperty("passkey_required", out _));
    }

    [Fact]
    [Trait("Rule", "REL-69")]
    [Trait("Rule", "REL-71")]
    [Trait("Rule", "REL-72")]
    public async Task REL69_on_needs_a_passkey_check_and_gives_recovery_codes_once()
    {
        await using var world = await StartAsync();
        var bot = await world.Builder.GetFromJsonAsync<JsonElement>($"/api/builder/bots/{world.BotId}", Cancel);
        Assert.Equal("vault", bot.GetProperty("passkey_site").GetString());

        var noCode = await SwitchAsync(world, new { on = true });
        var badCode = await SwitchAsync(world, new { on = true, code = "not-a-code" });
        Assert.Equal(HttpStatusCode.Forbidden, noCode.StatusCode);
        Assert.Equal("passkey_required", await ErrorOf(noCode));
        Assert.Equal(HttpStatusCode.Forbidden, badCode.StatusCode);

        var codes = await TurnOnAsync(world);

        Assert.Equal(10, codes.Length);
        Assert.All(codes, c => Assert.Matches("^[A-Z2-7]{4}-[A-Z2-7]{4}-[A-Z2-7]{4}-[A-Z2-7]{4}$", c));
        Assert.Equal(1L, await AuditCountAsync(world.App, "bot.passkey"));
        Assert.Equal(1L, await AuditCountAsync(world.App, "bot.passkey.check"));
        // Only the hashes are kept.
        Assert.Equal(0L, await PostgresServer.ScalarAsync<long>(world.App.ConnectionString,
            $"SELECT count(*) FROM relay.bot_recovery_codes WHERE encode(code_hash, 'escape') LIKE '%{codes[0][..4]}%'"));
        Assert.True((await world.Builder.GetFromJsonAsync<JsonElement>($"/api/builder/bots/{world.BotId}", Cancel)).GetProperty("passkey").GetBoolean());
    }

    [Fact]
    [Trait("Rule", "REL-72")]
    [Trait("Rule", "SITE-65")]
    public async Task REL72_settings_resume_after_fresh_verification_and_survive_a_reload()
    {
        await using var world = await StartAsync();
        world.App.Time.Advance(TimeSpan.FromMinutes(6));
        var token = await StartCheckAsync(world, "settings");
        Assert.Equal("fresh_passkey_required", await ErrorOf(await ConfirmAsync(world, token)));

        async Task<HttpResponseMessage> LoginAsync(bool verified)
        {
            var options = await PostAsync(world.Site, "/.dalan/passkey/login/options", new { });
            var credential = world.Passkey.Get(await JsonOf(options), Vault, verified);
            return await PostAsync(world.Site, "/.dalan/passkey/login", new { credential, @return = "/.dalan/passkey/bot" });
        }

        Assert.Equal("passkey_failed", await ErrorOf(await LoginAsync(verified: false)));
        Assert.Equal("fresh_passkey_required", await ErrorOf(await ConfirmAsync(world, token)));
        Assert.False(await SwitchOnPageAsync(world));

        var login = await LoginAsync(verified: true);
        Assert.Equal("/.dalan/passkey/bot", (await JsonOf(login)).GetProperty("next").GetString());
        var code = await CodeAsync(world, "settings", token);
        Assert.False(await SwitchOnPageAsync(world));
        var save = await SwitchAsync(world, new { on = true, code });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        Assert.True((await JsonOf(save)).GetProperty("bot").GetProperty("passkey").GetBoolean());
        Assert.True(await SwitchOnPageAsync(world));
    }

    [Fact]
    [Trait("Rule", "REL-69")]
    public async Task REL69_a_public_bot_cannot_turn_it_on()
    {
        await using var world = await StartAsync(isPrivate: false);

        var on = await SwitchAsync(world, new { on = true, code = await CodeAsync(world, "settings") });

        Assert.Equal(HttpStatusCode.Conflict, on.StatusCode);
        Assert.Equal("bot_not_private", await ErrorOf(on));
    }

    [Fact]
    [Trait("Rule", "REL-72")]
    public async Task REL72_an_owner_with_no_passkey_site_cannot_start_a_check()
    {
        await using var world = await StartAsync(passkeySite: false);

        var bot = await world.Builder.GetFromJsonAsync<JsonElement>($"/api/builder/bots/{world.BotId}", Cancel);
        var check = await world.Builder.PostAsJsonAsync($"/api/bots/{world.BotId}/passkey/check", new { @for = "settings" }, Cancel);

        Assert.Equal(JsonValueKind.Null, bot.GetProperty("passkey_site").ValueKind);
        Assert.Equal(HttpStatusCode.Conflict, check.StatusCode);
        Assert.Equal("no_passkey_site", await ErrorOf(check));
    }

    [Fact]
    [Trait("Rule", "REL-70")]
    [Trait("Rule", "REL-81")]
    public async Task REL70_a_normal_session_does_not_open_a_locked_bot()
    {
        await using var world = await StartAsync();
        await TurnOnAsync(world);

        foreach (var response in await ChatCallsAsync(world.Builder, world.BotId))
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("passkey_required", await ErrorOf(response));
        }

        var found = await world.Builder.GetFromJsonAsync<JsonElement>("/api/bots/by-username/homebot", Cancel);
        Assert.True(found.GetProperty("passkey_required").GetBoolean());
        Assert.Equal(world.BotId, found.GetProperty("id").GetInt64());
        Assert.False(found.TryGetProperty("started", out _));
        Assert.False(found.TryGetProperty("console_url", out _));
        // An access key opens no chat at all (Client API calls take only a session).
        Assert.Equal(HttpStatusCode.Unauthorized, (await world.App.Agent((await world.App.BuilderAsync("Other")).Key)
            .GetAsync($"/api/bots/{world.BotId}/messages", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-74")]
    [Trait("Rule", "REL-75")]
    public async Task REL74_a_locked_bot_deletes_nothing_without_the_passkey_check()
    {
        await using var world = await StartAsync();
        (await world.Builder.PostAsJsonAsync($"/api/bots/{world.BotId}/messages", new { text = "keep me" }, Cancel)).EnsureSuccessStatusCode();
        await TurnOnAsync(world);

        foreach (var path in (string[])["messages/1", "messages?up_to=1"])
        {
            var response = await world.Builder.DeleteAsync($"/api/bots/{world.BotId}/{path}", Cancel);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("passkey_required", await ErrorOf(response));
        }

        Assert.Equal(1L, await PostgresServer.ScalarAsync<long>(world.App.ConnectionString,
            "SELECT count(*) FROM relay.messages WHERE NOT deleted AND content::text LIKE '%keep me%'"));
    }

    [Fact]
    [Trait("Rule", "REL-70")]
    [Trait("Rule", "SITE-64")]
    public async Task REL70_the_check_opens_the_chat_and_its_code_works_once()
    {
        await using var world = await StartAsync();
        await TurnOnAsync(world);

        // SITE-64: the browser is still logged in on the console site, so no new passkey prompt: the check answers at once.
        var code = await CodeAsync(world, "chat");
        var unlock = await UnlockAsync(world.Builder, world.BotId, code);

        Assert.Equal(HttpStatusCode.OK, unlock.StatusCode);
        foreach (var response in await ChatCallsAsync(world.Builder, world.BotId))
            Assert.True(response.IsSuccessStatusCode, response.RequestMessage!.RequestUri!.ToString());
        Assert.False((await world.Builder.GetFromJsonAsync<JsonElement>("/api/bots/by-username/homebot", Cancel)).TryGetProperty("passkey_required", out _));
        Assert.Equal(HttpStatusCode.Forbidden, (await UnlockAsync(world.Builder, world.BotId, code)).StatusCode);
        Assert.Equal(1L, await AuditCountAsync(world.App, "bot.passkey.unlock"));

        // REL-70: the browser's check ends after Relay:BotPasskeyHours.
        world.App.Time.Advance(TimeSpan.FromHours(13));
        // The login's short access token ends too: a refresh keeps the login, not the check.
        (await world.Builder.PostAsync("/api/auth/refresh", content: null, Cancel)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await world.Builder.GetAsync($"/api/bots/{world.BotId}/qr", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-70")]
    public async Task REL70_the_bot_itself_does_not_change()
    {
        await using var world = await StartAsync();
        (await world.Builder.PostAsJsonAsync($"/api/bots/{world.BotId}/messages", new { text = "/start" }, Cancel)).EnsureSuccessStatusCode();
        await TurnOnAsync(world);

        var bot = world.App.CreateClient();
        bot.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", world.Token);
        var updates = await bot.GetAsync("/v1/updates?timeout=0", Cancel);
        var sent = await bot.PostAsJsonAsync("/v1/messages", new { user_id = world.UserId, text = "secret answer" }, Cancel);

        Assert.Equal(HttpStatusCode.OK, updates.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        // REL-70: the push says only that a message came, never its text.
        var deadline = DateTime.UtcNow.AddSeconds(10);
        var tag = $"bot-{world.BotId}";
        while (!world.Pushes.Sent.Any(p => p.Note.Tag == tag) && DateTime.UtcNow < deadline) await Task.Delay(50, Cancel);
        var (to, note) = Assert.Single(world.Pushes.Sent, p => p.Note.Tag == tag);
        Assert.Equal(world.UserId, to);
        Assert.DoesNotContain("secret", note.Body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "REL-70")]
    public async Task REL70_the_live_stream_leaves_out_a_locked_bot()
    {
        await using var world = await StartAsync();
        var other = await world.Builder.PostAsJsonAsync("/api/builder/bots", new { username = "openbot", name = "Open" }, Cancel);
        var openBot = await JsonOf(other);
        var openId = openBot.GetProperty("id").GetInt64();
        (await world.Builder.PostAsJsonAsync($"/api/bots/{openId}/messages", new { text = "/start" }, Cancel)).EnsureSuccessStatusCode();
        (await world.Builder.PostAsJsonAsync($"/api/bots/{world.BotId}/messages", new { text = "/start" }, Cancel)).EnsureSuccessStatusCode();
        // Turning on does not open the chat in this browser: it was never checked for the chat.
        await TurnOnAsync(world);

        using var stream = await world.Builder.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead, Cancel);
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(Cancel));
        Assert.Equal(": connected", await reader.ReadLineAsync(Cancel));
        await SendAsBotAsync(world, world.Token, "locked text");
        await SendAsBotAsync(world, openBot.GetProperty("token").GetString()!, "open text");

        string? data = null;
        while (data is null && await reader.ReadLineAsync(Cancel) is { } line)
        {
            if (line.StartsWith("data: ", StringComparison.Ordinal) && line.Contains("\"message\"", StringComparison.Ordinal)) data = line;
        }

        Assert.Contains("open text", data, StringComparison.Ordinal);
        Assert.DoesNotContain("locked text", data, StringComparison.Ordinal);
    }

    private static async Task SendAsBotAsync(World world, string token, string text)
    {
        var bot = world.App.CreateClient();
        bot.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        (await bot.PostAsJsonAsync("/v1/messages", new { user_id = world.UserId, text }, Cancel)).EnsureSuccessStatusCode();
    }

    [Fact]
    [Trait("Rule", "SITE-65")]
    public async Task SITE65_a_code_is_only_for_its_owner_and_bot_and_only_in_time()
    {
        await using var world = await StartAsync();
        await TurnOnAsync(world);
        var second = await world.Builder.PostAsJsonAsync("/api/builder/bots", new { username = "secondbot", name = "Second" }, Cancel);
        var secondId = (await JsonOf(second)).GetProperty("id").GetInt64();
        var (stranger, _) = await world.App.LoginAsync("Stranger");

        var code = await CodeAsync(world, "chat");
        // Another user: the private bot does not exist for them (REL-64), so the code goes nowhere.
        Assert.Equal(HttpStatusCode.NotFound, (await UnlockAsync(stranger, world.BotId, code)).StatusCode);
        // The same owner, another bot.
        Assert.Equal(HttpStatusCode.Forbidden, (await UnlockAsync(world.Builder, secondId, code)).StatusCode);
        // Too late.
        world.App.Time.Advance(TimeSpan.FromSeconds(121));
        Assert.Equal(HttpStatusCode.Forbidden, (await UnlockAsync(world.Builder, world.BotId, code)).StatusCode);

        // A token is used once too.
        var token = await StartCheckAsync(world, "chat");
        Assert.Equal(HttpStatusCode.OK, (await ConfirmAsync(world, token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(world, token)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "SITE-65")]
    public async Task SITE65_the_way_back_is_only_a_path_of_dalan()
    {
        await using var world = await StartAsync();
        var checks = world.App.Services.GetRequiredService<IBotPasskeyChecks>();

        foreach (var path in new[] { "//evil.example", "/\\evil.example", "https://evil.example", "evil.example", "" })
            Assert.Null(await checks.StartAsync(world.UserId, world.BotId, null, path, fresh: false, Cancel));
        Assert.NotNull(await checks.StartAsync(world.UserId, world.BotId, null, "/@homebot", fresh: false, Cancel));
    }

    [Fact]
    [Trait("Rule", "SITE-65")]
    public async Task SITE65_without_a_passkey_session_the_page_logs_in_first_and_settings_need_a_fresh_one()
    {
        await using var world = await StartAsync();

        var stranger = world.App.Visitor("vault", "9.9.9.9:1000");
        var noSession = await ConfirmAsync(world, await StartCheckAsync(world, "chat"), stranger);
        Assert.Equal(HttpStatusCode.Unauthorized, noSession.StatusCode);
        Assert.Equal("passkey_required", await ErrorOf(noSession));

        world.App.Time.Advance(TimeSpan.FromMinutes(6));
        var stale = await ConfirmAsync(world, await StartCheckAsync(world, "settings"));
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        Assert.Equal("fresh_passkey_required", await ErrorOf(stale));
        // The same session still opens a chat: one check for the console and the bot.
        Assert.Equal(HttpStatusCode.OK, (await ConfirmAsync(world, await StartCheckAsync(world, "chat"))).StatusCode);

        // The page itself is the site's own, with no script from elsewhere.
        var page = await world.Site.GetAsync("/.dalan/passkey/bot", Cancel);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("script-src 'nonce-", page.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "REL-69")]
    [Trait("Rule", "REL-71")]
    public async Task REL71_a_recovery_code_turns_it_off_once()
    {
        await using var world = await StartAsync();
        var codes = await TurnOnAsync(world);

        Assert.Equal(HttpStatusCode.Forbidden, (await SwitchAsync(world, new { on = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SwitchAsync(world, new { on = false, recovery_code = "AAAA-BBBB-CCCC-DDDD" })).StatusCode);
        var off = await SwitchAsync(world, new { on = false, recovery_code = codes[3].Replace("-", " ", StringComparison.Ordinal) });
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.False((await JsonOf(off)).GetProperty("bot").GetProperty("passkey").GetBoolean());

        // Off: the chat opens with a normal session again, and the other codes are gone.
        Assert.Equal(HttpStatusCode.OK, (await world.Builder.GetAsync($"/api/bots/{world.BotId}/qr", Cancel)).StatusCode);
        await TurnOnAsync(world);
        Assert.Equal(HttpStatusCode.Forbidden, (await SwitchAsync(world, new { on = false, recovery_code = codes[4] })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SwitchAsync(world, new { on = false, code = await CodeAsync(world, "settings") })).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-72")]
    public async Task REL72_making_it_public_needs_a_check_and_turns_it_off()
    {
        await using var world = await StartAsync();
        await TurnOnAsync(world);
        var path = $"/api/builder/bots/{world.BotId}/visibility";

        var refused = await world.Builder.PutAsJsonAsync(path, new { @private = false }, Cancel);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("passkey_required", await ErrorOf(refused));

        var made = await world.Builder.PutAsJsonAsync(path, new { @private = false, code = await CodeAsync(world, "settings") }, Cancel);
        Assert.Equal(HttpStatusCode.OK, made.StatusCode);
        var bot = await JsonOf(made);
        Assert.False(bot.GetProperty("private").GetBoolean());
        Assert.False(bot.GetProperty("passkey").GetBoolean());
        Assert.Equal(2L, await AuditCountAsync(world.App, "bot.passkey"));
    }
}
