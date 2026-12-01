using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>m97: a bot says what it is doing ("typing"), and the user's open streams hear it.</summary>
public class ChatActionTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> ActAsync(Chat chat, object body, long? userId = null) =>
        chat.Bot.PostAsJsonAsync($"/v1/chats/{userId ?? chat.UserId}/action", body, Cancel);

    /// <summary>The data of the next "action" event; heartbeats and message events are skipped.</summary>
    private static async Task<JsonElement> NextActionAsync(EventStreamReader stream)
    {
        var block = await stream.NextAsync();
        while (!block!.StartsWith("event: action", StringComparison.Ordinal)) block = await stream.NextAsync();
        return JsonSerializer.Deserialize<JsonElement>(block.Split('\n')[1]["data: ".Length..]);
    }

    [Fact]
    [Trait("Rule", "REL-62")]
    [Trait("Rule", "LIVE-11")]
    public async Task REL62_typing_reaches_the_users_stream_with_its_time()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var stream = await EventStreamReader.OpenAsync(chat.Browser);

        var response = await ActAsync(chat, new { action = "typing" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("ok").GetBoolean());
        var data = await NextActionAsync(stream);
        Assert.Equal(chat.BotId, data.GetProperty("bot_id").GetInt64());
        Assert.Equal("typing", data.GetProperty("action").GetString());
        Assert.Equal(5, data.GetProperty("seconds").GetInt32());
    }

    [Fact]
    [Trait("Rule", "LIVE-11")]
    public async Task LIVE11_seconds_follow_the_setting()
    {
        await using var app = await RelayApp.StartAsync(postgres, ("Relay:ChatActionSeconds", "8"));
        var chat = await Chat.StartAsync(app);
        using var stream = await EventStreamReader.OpenAsync(chat.Browser);

        await ActAsync(chat, new { action = "upload_document" });

        var data = await NextActionAsync(stream);
        Assert.Equal("upload_document", data.GetProperty("action").GetString());
        Assert.Equal(8, data.GetProperty("seconds").GetInt32());
    }

    [Fact]
    [Trait("Rule", "LIVE-11")]
    public async Task LIVE11_only_the_chats_user_hears_it()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var (other, _) = await app.LoginAsync();
        using var stream = await EventStreamReader.OpenAsync(other);

        await ActAsync(chat, new { action = "typing" });

        Assert.True(await stream.IsQuietAsync());
    }

    [Fact]
    [Trait("Rule", "REL-62")]
    public async Task REL62_action_is_not_stored()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var before = await chat.MessageAsync(1);

        await ActAsync(chat, new { action = "typing" });

        var page = (await chat.PageAsync()).GetProperty("messages");
        Assert.Equal(1, page.GetArrayLength());
        Assert.Equal(before.GetProperty("version").GetInt64(), page[0].GetProperty("version").GetInt64());
    }

    [Fact]
    [Trait("Rule", "REL-62")]
    public async Task REL62_unknown_action_is_bad_action()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var response = await ActAsync(chat, new { action = "dancing" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_action", (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("error").GetString());
    }

    [Fact]
    [Trait("Rule", "REL-62")]
    public async Task REL62_user_who_never_started_the_bot_is_chat_not_active()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var (_, stranger) = await app.LoginAsync();

        var response = await ActAsync(chat, new { action = "typing" }, stranger);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("chat_not_active", (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("error").GetString());
    }
}
