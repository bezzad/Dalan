using System.Net;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

public class DeleteChatTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> DeleteChatAsync(HttpClient browser, long botId) =>
        browser.DeleteAsync($"/api/bots/{botId}/chat", Cancel);

    private static async Task<string?[]> UsernamesAsync(HttpClient browser) =>
        [.. (await browser.JsonAsync("/api/bots")).GetProperty("bots").EnumerateArray().Select(b => b.GetProperty("username").GetString())];

    [Fact]
    [Trait("Rule", "REL-58")]
    [Trait("Rule", "REL-13")]
    [Trait("Rule", "REL-14")]
    public async Task REL58_a_deleted_chat_leaves_the_list_and_the_bot_cannot_write()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, token) = await app.AddBotAsync("theirbot");
        var (kept, _) = await app.AddBotAsync("keptbot");
        var (me, userId) = await app.LoginAsync("Me");
        await me.SayAsync(botId, "/start");
        await me.SayAsync(kept, "/start");

        var response = await DeleteChatAsync(me, botId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["keptbot"], await UsernamesAsync(me));
        Assert.False((await me.JsonAsync("/api/bots/by-username/theirbot")).GetProperty("started").GetBoolean());
        var write = await app.BotClient(token).SendAsync(userId, "still here?");
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal("chat_not_active", await write.ErrorCodeAsync());
        // The messages stay for the admin until the normal expiry (REL-44).
        Assert.Contains(await app.MessagesAsync(), m => m.BotId == botId && m.UserId == userId);
    }

    [Fact]
    [Trait("Rule", "REL-58")]
    public async Task REL58_a_new_message_starts_the_chat_again()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, token) = await app.AddBotAsync("theirbot");
        var (me, userId) = await app.LoginAsync("Me");
        await me.SayAsync(botId, "/start");
        await DeleteChatAsync(me, botId);

        Assert.Equal(HttpStatusCode.OK, (await me.SayAsync(botId, "/start")).StatusCode);

        Assert.Equal(["theirbot"], await UsernamesAsync(me));
        Assert.True((await me.JsonAsync("/api/bots/by-username/theirbot")).GetProperty("started").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await app.BotClient(token).SendAsync(userId, "welcome back")).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-58")]
    public async Task REL58_no_chat_is_404()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, _) = await app.AddBotAsync();
        var (me, _) = await app.LoginAsync();
        var (them, _) = await app.LoginAsync("Them");
        await them.SayAsync(botId, "/start");

        var response = await DeleteChatAsync(me, botId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("chat_not_found", await response.ErrorCodeAsync());
        Assert.Equal(1, (await them.JsonAsync("/api/bots")).GetProperty("bots").GetArrayLength());
    }
}
