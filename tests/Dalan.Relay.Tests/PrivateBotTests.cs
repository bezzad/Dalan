using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>REL-64: a private bot is only its builder's.</summary>
public class PrivateBotTests(PostgresServer postgres)
{
    private const string AdminPhone = "09129990001";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private sealed record World(DalanApp App, HttpClient Admin, HttpClient Builder, long BuilderId, long BotId, string Token) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    /// <summary>An approved builder with the bot `mypcbot`.</summary>
    private async Task<World> StartAsync()
    {
        var app = await RelayApp.StartAsync(postgres, ("Identity:AdminPhones", AdminPhone));
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        var (builder, builderId) = await app.LoginAsync("Builder");
        (await admin.PostAsJsonAsync($"/api/admin/users/{builderId}/builder", new { approve = true }, Cancel)).EnsureSuccessStatusCode();
        var created = await builder.PostAsJsonAsync("/api/builder/bots", new { username = "mypcbot", name = "My PC" }, Cancel);
        created.EnsureSuccessStatusCode();
        var bot = await created.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        return new World(app, admin, builder, builderId, bot.GetProperty("id").GetInt64(), bot.GetProperty("token").GetString()!);
    }

    private static Task<HttpResponseMessage> SetAsync(HttpClient builder, long botId, object body) =>
        builder.PutAsJsonAsync($"/api/builder/bots/{botId}/visibility", body, Cancel);

    [Fact]
    [Trait("Rule", "REL-64")]
    public async Task REL64_a_bot_is_public_until_its_builder_makes_it_private()
    {
        await using var world = await StartAsync();
        Assert.False((await world.Builder.JsonAsync($"/api/builder/bots/{world.BotId}")).GetProperty("private").GetBoolean());

        var response = await SetAsync(world.Builder, world.BotId, new { @private = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("private").GetBoolean());
        var audit = (await world.Admin.JsonAsync("/api/admin/audit")).GetProperty("rows").EnumerateArray()
            .Select(r => r.GetProperty("action").GetString()).ToList();
        Assert.Contains("bot.visibility", audit);
    }

    [Fact]
    [Trait("Rule", "REL-64")]
    public async Task REL64_a_bad_body_or_another_builder_is_refused()
    {
        await using var world = await StartAsync();
        var (stranger, _) = await world.App.LoginAsync("Stranger");

        Assert.Equal(HttpStatusCode.BadRequest, (await SetAsync(world.Builder, world.BotId, new { visibility = "secret" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetAsync(world.Admin, 999999, new { @private = true })).StatusCode);
        // A user who is no builder never reaches the call (REL-36), and so cannot change this bot.
        Assert.Equal(HttpStatusCode.Forbidden, (await SetAsync(stranger, world.BotId, new { @private = true })).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-64")]
    public async Task REL64_a_stranger_cannot_find_write_to_or_see_the_qr_of_a_private_bot()
    {
        await using var world = await StartAsync();
        (await SetAsync(world.Builder, world.BotId, new { @private = true })).EnsureSuccessStatusCode();
        var (stranger, _) = await world.App.LoginAsync("Stranger");

        var find = await stranger.GetAsync("/api/bots/by-username/mypcbot", Cancel);
        var write = await stranger.SayAsync(world.BotId, "/start");
        var qr = await stranger.GetAsync($"/api/bots/{world.BotId}/qr", Cancel);

        foreach (var response in new[] { find, write, qr })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("bot_not_found", await response.ErrorCodeAsync());
        }

        // REL-54: the app manifest stays public, so the builder can install the bot.
        Assert.Equal(HttpStatusCode.OK, (await world.App.CreateClient().GetAsync("/@mypcbot/manifest.webmanifest", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-64")]
    public async Task REL64_the_builder_still_finds_and_writes_to_a_private_bot()
    {
        await using var world = await StartAsync();
        (await SetAsync(world.Builder, world.BotId, new { @private = true })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await world.Builder.GetAsync("/api/bots/by-username/mypcbot", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await world.Builder.SayAsync(world.BotId, "/start")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await world.Builder.GetAsync($"/api/bots/{world.BotId}/qr", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await world.App.BotClient(world.Token).SendAsync(world.BuilderId, "hello owner")).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-64")]
    public async Task REL64_making_it_private_stops_other_chats_and_leaves_the_showcase()
    {
        await using var world = await StartAsync();
        var (user, userId) = await world.App.LoginAsync("User");
        await user.SayAsync(world.BotId, "/start");
        await world.Builder.SayAsync(world.BotId, "/start");
        (await world.Builder.PutAsJsonAsync($"/api/builder/bots/{world.BotId}/showcase",
            new { description = "My computer", category = "tools" }, Cancel)).EnsureSuccessStatusCode();

        (await SetAsync(world.Builder, world.BotId, new { @private = true })).EnsureSuccessStatusCode();

        var bot = world.App.BotClient(world.Token);
        var toUser = await bot.SendAsync(userId, "still there?");
        Assert.Equal(HttpStatusCode.Forbidden, toUser.StatusCode);
        Assert.Equal("chat_not_active", await toUser.ErrorCodeAsync());
        Assert.Equal(HttpStatusCode.OK, (await bot.SendAsync(world.BuilderId, "hello owner")).StatusCode);
        Assert.Equal(0, (await user.JsonAsync("/api/bots")).GetProperty("bots").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, (await world.Builder.JsonAsync($"/api/builder/bots/{world.BotId}")).GetProperty("showcase").ValueKind);
    }

    [Fact]
    [Trait("Rule", "REL-64")]
    public async Task REL64_a_private_bot_cannot_ask_for_the_showcase_and_public_again_works()
    {
        await using var world = await StartAsync();
        (await SetAsync(world.Builder, world.BotId, new { @private = true })).EnsureSuccessStatusCode();

        var ask = await world.Builder.PutAsJsonAsync($"/api/builder/bots/{world.BotId}/showcase",
            new { description = "My computer", category = "tools" }, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, ask.StatusCode);
        Assert.Equal("bot_private", await ask.ErrorCodeAsync());

        (await SetAsync(world.Builder, world.BotId, new { @private = false })).EnsureSuccessStatusCode();
        var (stranger, _) = await world.App.LoginAsync("Stranger");
        Assert.Equal(HttpStatusCode.OK, (await stranger.GetAsync("/api/bots/by-username/mypcbot", Cancel)).StatusCode);
    }
}
