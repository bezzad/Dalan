using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Relay.Chats;
using Dalan.Relay.Files;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Dalan.Relay.Tests;

/// <summary>A user deletes a message or clears a chat (m403: REL-74 to REL-76, REL-16, REL-30, REL-52, Q-07, Q-10, LIVE-02).</summary>
public class DeleteMessageTests(PostgresServer postgres)
{
    private const string AdminPhone = "09129990001";

    private static readonly string[][] Menu = [["Menu"]];

    private static readonly object Buttons = new[] { new[] { new { text = "Yes", callback_data = "yes" } } };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Several user messages may wait at the same time.</summary>
    private Task<DalanApp> StartAsync(params (string Key, string Value)[] settings) =>
        RelayApp.StartAsync(postgres, [("Relay:LatestCommandWins", "false"), .. settings]);

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient browser, long botId, long id) =>
        browser.DeleteAsync($"/api/bots/{botId}/messages/{id}", Cancel);

    private static Task<HttpResponseMessage> ClearAsync(HttpClient browser, long botId, string query) =>
        browser.DeleteAsync($"/api/bots/{botId}/messages?{query}", Cancel);

    private static async Task<JsonElement> OkAsync(Task<HttpResponseMessage> call)
    {
        var response = await call;
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Cancel)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private static async Task ErrorAsync(HttpStatusCode status, string code, Task<HttpResponseMessage> call)
    {
        var response = await call;
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await response.ErrorCodeAsync());
    }

    private static long Version(JsonElement message) => message.GetProperty("version").GetInt64();

    private static long Oldest(JsonElement page) => page.GetProperty("oldest").GetInt64();

    private static void IsStub(JsonElement message)
    {
        Assert.True(message.GetProperty("deleted").GetBoolean());
        Assert.Equal("", message.GetProperty("text").GetString());
        foreach (var gone in (string[])["file", "inline_keyboard", "entities", "reply_to", "pinned"]) Assert.False(message.TryGetProperty(gone, out _), gone);
    }

    private static async Task<long> SaysAsync(HttpClient browser, long botId, string text, long? replyTo = null) =>
        (await OkAsync(browser.PostAsJsonAsync($"/api/bots/{botId}/messages", new { text, reply_to = replyTo }, Cancel))).GetProperty("id").GetInt64();

    private static async Task<long> BotRepliesAsync(Chat chat, string text, long replyTo) =>
        (await OkAsync(chat.Bot.PostAsJsonAsync("/v1/messages", new { user_id = chat.UserId, text, reply_to = replyTo }, Cancel))).GetProperty("id").GetInt64();

    /// <summary>A chat with the messages 1 (user) to <paramref name="last"/> (bot).</summary>
    private static async Task<Chat> ChatAsync(DalanApp app, int last)
    {
        var chat = await Chat.StartAsync(app);
        for (var i = 2; i <= last; i++) Assert.Equal(i, await chat.BotSaysAsync($"text {i}"));
        return chat;
    }

    private static Task<long> CountAsync(Chat chat, string where = "true") => PostgresServer.ScalarAsync<long>(chat.App.ConnectionString,
        $"SELECT count(*) FROM relay.messages WHERE bot_id = {chat.BotId} AND user_id = {chat.UserId} AND {where}");

    private static async Task<string> FileIdAsync(HttpResponseMessage sent) =>
        (await OkAsync(Task.FromResult(sent))).GetProperty("file").GetProperty("id").GetString()!;

    private static async Task<HttpStatusCode> FileOfUserAsync(HttpClient browser, long botId, string fileId) =>
        (await browser.GetAsync($"/api/bots/{botId}/files/{fileId}", Cancel)).StatusCode;

    private static async Task<HttpStatusCode> FileOfBotAsync(Chat chat, string fileId) =>
        (await chat.Bot.GetAsync($"/v1/files/{fileId}", Cancel)).StatusCode;

    /// <summary>Runs <paramref name="call"/> while another transaction holds the chat, does <paramref name="meanwhile"/> in it, and lets go.</summary>
    private static Task<T> WhileLockedAsync<T>(Chat chat, Func<Task<T>> call, Func<NpgsqlConnection, Task> meanwhile) =>
        WhileLockedAsync(chat, $"SELECT 1 FROM relay.memberships WHERE bot_id = {chat.BotId} AND user_id = {chat.UserId} FOR UPDATE", call, meanwhile);

    private static async Task<T> WhileLockedAsync<T>(Chat chat, string locked, Func<Task<T>> call, Func<NpgsqlConnection, Task> meanwhile)
    {
        await using var connection = new NpgsqlConnection(chat.App.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await RunAsync(connection, locked);
        var waiting = call();
        await BlockedAsync(chat.App, 1);
        await meanwhile(connection);
        await transaction.CommitAsync(Cancel);
        return await waiting;
    }

    private static async Task RunAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    /// <summary>Waits until this many calls of the server wait for a lock.</summary>
    private static async Task BlockedAsync(DalanApp app, long calls)
    {
        for (var i = 0; i < 300; i++)
        {
            if (await PostgresServer.ScalarAsync<long>(app.ConnectionString,
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'") >= calls) return;
            await Task.Delay(50, Cancel);
        }

        Assert.Fail("no call waits for the lock");
    }

    [Fact]
    [Trait("Rule", "REL-74")]
    public async Task REL74_user_deletes_a_message_of_either_side()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        var answer = await chat.BotSaysAsync("secret", Buttons);
        await chat.PinAsync(answer);

        var first = await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 1));
        var second = await OkAsync(DeleteAsync(chat.Browser, chat.BotId, answer));

        IsStub(first);
        IsStub(second);
        Assert.Equal((1L, "user"), (first.GetProperty("id").GetInt64(), first.GetProperty("from").GetString()));
        Assert.Equal((answer, "bot"), (second.GetProperty("id").GetInt64(), second.GetProperty("from").GetString()));
        Assert.True(Version(first) > 3 && Version(second) > Version(first), "each delete has a new version");
        var page = await chat.PageAsync();
        Assert.Equal(JsonValueKind.Null, page.GetProperty("pinned").ValueKind);
        Assert.All(page.GetProperty("messages").EnumerateArray(), IsStub);
        await ErrorAsync(HttpStatusCode.NotFound, "message_not_found", chat.EditAsync(answer, new { text = "again" }));
        Assert.Equal(0, await CountAsync(chat, "content::text LIKE '%secret%'"));
    }

    [Fact]
    [Trait("Rule", "REL-74")]
    public async Task REL74_a_second_delete_gives_the_same_stub()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 2);

        var first = await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 2));
        var second = await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 2));

        IsStub(second);
        Assert.Equal(Version(first), Version(second));
    }

    [Fact]
    [Trait("Rule", "REL-74")]
    public async Task REL74_the_chat_goes_on_after_its_last_message_is_deleted()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 5);

        await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 5));

        Assert.Equal(6, await chat.BotSaysAsync("still here"));
        Assert.Equal(1, (await chat.Browser.JsonAsync("/api/bots")).GetProperty("bots").GetArrayLength());
    }

    [Fact]
    [Trait("Rule", "REL-74")]
    public async Task REL74_the_reply_keyboard_stays_in_the_stub()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        await OkAsync(chat.Bot.PostAsJsonAsync("/v1/messages",
            new { user_id = chat.UserId, text = "pick", reply_keyboard = Menu, reply_keyboard_persistent = true }, Cancel));
        await OkAsync(chat.Bot.PostAsJsonAsync("/v1/messages", new { user_id = chat.UserId, text = "removed", reply_keyboard = Array.Empty<string[]>() }, Cancel));

        var stub = await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 2));
        var empty = await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 3));

        IsStub(stub);
        Assert.Equal("Menu", stub.GetProperty("reply_keyboard")[0][0].GetString());
        Assert.True(stub.GetProperty("reply_keyboard_options").GetProperty("persistent").GetBoolean());
        // An empty one says "remove": without it an older keyboard would come back.
        Assert.Equal(0, empty.GetProperty("reply_keyboard").GetArrayLength());
        Assert.Equal("Menu", (await chat.MessageAsync(2)).GetProperty("reply_keyboard")[0][0].GetString());
    }

    [Fact]
    [Trait("Rule", "REL-74")]
    public async Task REL74_only_the_users_own_chat()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 9);
        var (other, _) = await app.LoginAsync("Bob");
        var (stranger, _) = await app.LoginAsync("Eve");
        await SaysAsync(other, chat.BotId, "/start");

        await ErrorAsync(HttpStatusCode.NotFound, "message_not_found", DeleteAsync(other, chat.BotId, 9));
        await ErrorAsync(HttpStatusCode.NotFound, "chat_not_found", DeleteAsync(stranger, chat.BotId, 9));
        Assert.Equal(HttpStatusCode.Unauthorized, (await DeleteAsync(app.Browser(), chat.BotId, 9)).StatusCode);

        Assert.Equal("text 9", (await chat.MessageAsync(9)).GetProperty("text").GetString());
    }

    [Fact]
    [Trait("Rule", "REL-74")]
    [Trait("Rule", "REL-75")]
    public async Task REL74_works_in_a_stopped_chat_and_with_a_suspended_bot()
    {
        await using var app = await StartAsync(("Identity:AdminPhones", AdminPhone));
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        var chat = await ChatAsync(app, 4);
        (await chat.Browser.DeleteAsync($"/api/bots/{chat.BotId}/chat", Cancel)).EnsureSuccessStatusCode();

        IsStub(await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 2)));
        (await admin.PostAsJsonAsync($"/api/admin/bots/{chat.BotId}/suspend", new { suspended = true }, Cancel)).EnsureSuccessStatusCode();
        IsStub(await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 3)));
        Assert.True((await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=4"))).GetProperty("cleared").GetBoolean());

        // Clearing does not start the stopped chat again.
        Assert.Equal(0, (await chat.Browser.JsonAsync("/api/bots")).GetProperty("bots").GetArrayLength());
    }

    [Fact]
    [Trait("Rule", "REL-75")]
    [Trait("Rule", "REL-16")]
    public async Task REL75_clear_leaves_one_stub()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 5);
        await chat.PinAsync(2);

        var stub = await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=5"));

        IsStub(stub);
        Assert.True(stub.GetProperty("cleared").GetBoolean());
        Assert.Equal((5L, "bot"), (stub.GetProperty("id").GetInt64(), stub.GetProperty("from").GetString()));
        Assert.Equal(1, await CountAsync(chat));
        Assert.Equal(1, await CountAsync(chat, "seq = 5 AND deleted"));
        var page = await chat.PageAsync();
        Assert.Equal(JsonValueKind.Null, page.GetProperty("pinned").ValueKind);
        Assert.Equal(5, Oldest(page));
        Assert.Equal(0, (await chat.Browser.JsonAsync("/api/bots")).GetProperty("bots")[0].GetProperty("unread").GetInt32());
    }

    [Fact]
    [Trait("Rule", "REL-75")]
    public async Task REL75_the_chat_and_the_bot_stay()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 5);
        (await chat.Bot.PutAsJsonAsync("/v1/commands", new { commands = new[] { new { command = "help", description = "Help" } } }, Cancel)).EnsureSuccessStatusCode();

        await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=5"));

        Assert.Equal(1, (await chat.Browser.JsonAsync("/api/bots")).GetProperty("bots").GetArrayLength());
        Assert.True((await chat.Browser.JsonAsync("/api/bots/by-username/testbot")).GetProperty("started").GetBoolean());
        Assert.Equal(1, (await chat.Browser.JsonAsync($"/api/bots/{chat.BotId}/commands")).GetProperty("commands").GetArrayLength());
        Assert.Equal(6, await chat.BotSaysAsync("welcome back"));
        Assert.Equal(7, await SaysAsync(chat.Browser, chat.BotId, "thanks"));
    }

    [Fact]
    [Trait("Rule", "REL-75")]
    public async Task REL75_a_later_message_stays_also_when_the_call_is_repeated()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 6);

        await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=5"));
        var before = await chat.PageAsync();
        var again = await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=5"));

        Assert.True(again.GetProperty("cleared").GetBoolean());
        Assert.Equal(before.GetRawText(), (await chat.PageAsync()).GetRawText());
        Assert.Equal("text 6", (await chat.MessageAsync(6)).GetProperty("text").GetString());
        Assert.Equal(2, await CountAsync(chat));
    }

    [Fact]
    [Trait("Rule", "REL-75")]
    public async Task REL75_the_newest_keyboard_moves_to_the_stub()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        await chat.Bot.SendAsync(chat.UserId, "old", [["Old"]]);
        await chat.Bot.SendAsync(chat.UserId, "pick", Menu);
        await chat.BotSaysAsync("four");
        await chat.BotSaysAsync("five");

        var stub = await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=5"));

        Assert.Equal("Menu", stub.GetProperty("reply_keyboard")[0][0].GetString());
        Assert.Equal("Menu", (await chat.MessageAsync(5)).GetProperty("reply_keyboard")[0][0].GetString());
        // A second clear, with a later message, keeps the keyboard of the first stub.
        await chat.BotSaysAsync("six");
        var second = await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=6"));
        Assert.Equal("Menu", second.GetProperty("reply_keyboard")[0][0].GetString());
    }

    [Fact]
    [Trait("Rule", "REL-75")]
    public async Task REL75_other_users_and_other_bots_keep_their_messages()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 3);
        var (other, _) = await app.LoginAsync("Bob");
        await SaysAsync(other, chat.BotId, "I am Bob");
        var (second, _) = await app.AddBotAsync("secondbot");
        await SaysAsync(chat.Browser, second, "to the second bot");

        await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=3"));

        Assert.Equal("I am Bob", Assert.Single(await other.HistoryAsync(chat.BotId)).GetProperty("text").GetString());
        Assert.Equal("to the second bot", Assert.Single(await chat.Browser.HistoryAsync(second)).GetProperty("text").GetString());
    }

    [Fact]
    [Trait("Rule", "REL-75")]
    public async Task REL75_with_nothing_to_remove_there_is_no_change_and_no_event()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 5);
        await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=5"));
        var version = Version(await chat.MessageAsync(5));

        foreach (var upTo in (string[])["5", "99"])
        {
            var answer = await OkAsync(ClearAsync(chat.Browser, chat.BotId, $"up_to={upTo}"));
            Assert.Equal(5, answer.GetProperty("id").GetInt64());
            Assert.True(answer.GetProperty("cleared").GetBoolean());
        }

        Assert.Equal(version, Version(await chat.MessageAsync(5)));
        Assert.Equal(6, await chat.BotSaysAsync("next"));
        Assert.Equal("next", (await chat.MessageAsync(6)).GetProperty("text").GetString());
    }

    [Fact]
    [Trait("Rule", "REL-75")]
    public async Task REL75_a_bad_call_changes_nothing()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 3);
        var (stranger, _) = await app.LoginAsync("Eve");

        await ErrorAsync(HttpStatusCode.BadRequest, "bad_request", ClearAsync(chat.Browser, chat.BotId, ""));
        await ErrorAsync(HttpStatusCode.BadRequest, "bad_request", ClearAsync(chat.Browser, chat.BotId, "up_to=x"));
        await ErrorAsync(HttpStatusCode.NotFound, "chat_not_found", ClearAsync(stranger, chat.BotId, "up_to=3"));

        Assert.Equal(3, await CountAsync(chat, "NOT deleted"));
    }

    [Theory]
    [Trait("Rule", "REL-76")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task REL76_a_quote_loses_the_text_of_a_deleted_message(bool byUser)
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 2);
        var target = await SaysAsync(chat.Browser, chat.BotId, "my secret");
        var reply = await BotRepliesAsync(chat, "answer", target);
        var before = Version(await chat.MessageAsync(reply));

        (byUser ? await DeleteAsync(chat.Browser, chat.BotId, target) : await chat.DeleteAsync(target)).EnsureSuccessStatusCode();

        var kept = await chat.MessageAsync(reply);
        Assert.Equal("answer", kept.GetProperty("text").GetString());
        var quote = kept.GetProperty("reply_to");
        Assert.Equal("", quote.GetProperty("text").GetString());
        Assert.True(quote.GetProperty("deleted").GetBoolean());
        Assert.Equal((target, "user"), (quote.GetProperty("id").GetInt64(), quote.GetProperty("from").GetString()));
        Assert.True(Version(kept) > before, "a syncing client must learn of it");
        Assert.Equal(0, await CountAsync(chat, "content::text LIKE '%my secret%'"));
        // REL-76: the bot sees no quote any more.
        var edited = await OkAsync(chat.EditAsync(reply, new { text = "answer 2" }));
        Assert.False(edited.TryGetProperty("reply_to", out _));
        Assert.True((await chat.MessageAsync(reply)).GetProperty("reply_to").GetProperty("deleted").GetBoolean());
    }

    [Fact]
    [Trait("Rule", "REL-76")]
    public async Task REL76_a_kept_message_loses_its_quote_after_a_clear()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 5);
        var reply = await SaysAsync(chat.Browser, chat.BotId, "about that", 5);

        await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=5"));

        var kept = await chat.MessageAsync(reply);
        Assert.Equal("about that", kept.GetProperty("text").GetString());
        Assert.True(kept.GetProperty("reply_to").GetProperty("deleted").GetBoolean());
        Assert.Equal(0, await CountAsync(chat, "content::text LIKE '%text 5%'"));
    }

    [Fact]
    [Trait("Rule", "REL-16")]
    public async Task REL16_oldest_is_the_lowest_id_that_is_held()
    {
        await using var app = await StartAsync(("Relay:HistoryMessages", "2"), ("Relay:HistoryDays", "10"));
        var chat = await ChatAsync(app, 5);
        var sweeper = app.Services.GetRequiredService<HistorySweeper>();
        await PostgresServer.ExecuteAsync(app.ConnectionString, "UPDATE relay.messages SET delivery = 1 WHERE delivery = 0");

        await sweeper.SweepOnceAsync(Cancel);
        foreach (var query in (string[])["", "after=1", "before=5"]) Assert.Equal(4, Oldest(await chat.PageAsync(query)));

        app.Time.Advance(TimeSpan.FromDays(11));
        await sweeper.SweepOnceAsync(Cancel);
        (await chat.Browser.PostAsync("/api/auth/refresh", null, Cancel)).EnsureSuccessStatusCode();
        Assert.Equal(6, Oldest(await chat.PageAsync()));
    }

    [Fact]
    [Trait("Rule", "REL-30")]
    public async Task REL30_a_file_of_a_deleted_user_message_expires_at_once()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        var sent = await OkAsync(chat.UploadAsync([1, 2], "text/html", "a.html"));
        var fileId = sent.GetProperty("file").GetProperty("id").GetString()!;
        Assert.Equal(2, (await chat.Bot.UpdatesAsync()).Length);

        await OkAsync(DeleteAsync(chat.Browser, chat.BotId, sent.GetProperty("id").GetInt64()));

        Assert.Equal(HttpStatusCode.NotFound, await FileOfUserAsync(chat.Browser, chat.BotId, fileId));
        Assert.Equal(HttpStatusCode.NotFound, await FileOfBotAsync(chat, fileId));
        // REL-57: no new preview link either.
        Assert.Equal(HttpStatusCode.NotFound, (await chat.Browser.PostAsync($"/api/bots/{chat.BotId}/files/{fileId}/view", null, Cancel)).StatusCode);
        await app.Services.GetRequiredService<FileSweeper>().SweepOnceAsync(Cancel);
        Assert.False(File.Exists(Path.Combine(app.FileFolder, fileId)));
    }

    [Fact]
    [Trait("Rule", "REL-30")]
    public async Task REL30_the_bots_own_file_stays_for_others()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        var (bob, bobId) = await app.LoginAsync("Bob");
        await SaysAsync(bob, chat.BotId, "/start");
        var fileId = await FileIdAsync(await chat.BotUploadAsync([7, 8], "cat.jpg", "photo"));
        var again = new { user_id = bobId, file_id = fileId, kind = "photo", text = "" };
        await OkAsync(chat.Bot.PostAsJsonAsync("/v1/messages", again, Cancel));

        await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 2));
        await app.Services.GetRequiredService<FileSweeper>().SweepOnceAsync(Cancel);

        Assert.Equal(HttpStatusCode.NotFound, await FileOfUserAsync(chat.Browser, chat.BotId, fileId));
        Assert.Equal(HttpStatusCode.OK, await FileOfUserAsync(bob, chat.BotId, fileId));
        await OkAsync(chat.Bot.PostAsJsonAsync("/v1/messages", again, Cancel));
    }

    [Fact]
    [Trait("Rule", "REL-30")]
    public async Task REL30_a_users_file_that_another_chat_carries_stays()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        var (bob, bobId) = await app.LoginAsync("Bob");
        await SaysAsync(bob, chat.BotId, "/start");
        var shared = await FileIdAsync(await chat.UploadAsync([1], "image/png", "shared.png"));
        var alone = await FileIdAsync(await chat.UploadAsync([2], "image/png", "alone.png"));
        await OkAsync(chat.Bot.PostAsJsonAsync("/v1/messages", new { user_id = bobId, file_id = shared, kind = "photo", text = "" }, Cancel));

        await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=3"));
        await app.Services.GetRequiredService<FileSweeper>().SweepOnceAsync(Cancel);

        Assert.Equal(HttpStatusCode.NotFound, await FileOfUserAsync(chat.Browser, chat.BotId, shared));
        Assert.Equal(HttpStatusCode.OK, await FileOfUserAsync(bob, chat.BotId, shared));
        Assert.Equal(HttpStatusCode.NotFound, await FileOfBotAsync(chat, alone));
        Assert.False(File.Exists(Path.Combine(app.FileFolder, alone)));
    }

    [Fact]
    [Trait("Rule", "REL-30")]
    public async Task REL30_a_file_that_expires_during_a_send_is_not_sent()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        var fileId = await FileIdAsync(await chat.UploadAsync([1], "image/png", "a.png"));

        // A delete of its message has locked the file and makes it expire, at the moment the bot sends it on.
        var response = await WhileLockedAsync(chat, $"SELECT 1 FROM relay.files WHERE id = '{fileId}' FOR UPDATE",
            () => chat.Bot.PostAsJsonAsync("/v1/messages", new { user_id = chat.UserId, file_id = fileId, kind = "photo", text = "" }, Cancel),
            connection => RunAsync(connection, $"UPDATE relay.files SET expires_at = created_at WHERE id = '{fileId}'"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("file_not_found", await response.ErrorCodeAsync());
        Assert.Equal(2, await CountAsync(chat));
    }

    [Fact]
    [Trait("Rule", "REL-52")]
    public async Task REL52_a_target_deleted_during_the_send_is_404()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 3);

        var response = await WhileLockedAsync(chat,
            () => chat.Browser.PostAsJsonAsync($"/api/bots/{chat.BotId}/messages", new { text = "re", reply_to = 3 }, Cancel),
            connection => RunAsync(connection,
                $"UPDATE relay.messages SET deleted = true WHERE bot_id = {chat.BotId} AND user_id = {chat.UserId} AND seq = 3"));

        await ErrorAsync(HttpStatusCode.NotFound, "message_not_found", Task.FromResult(response));
        Assert.Equal(3, await CountAsync(chat));
        Assert.Equal(4, await chat.BotSaysAsync("no number was lost"));
    }

    [Fact]
    [Trait("Rule", "Q-10")]
    public async Task Q10_a_message_deleted_before_the_bot_reads_never_reaches_it()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);

        await OkAsync(DeleteAsync(chat.Browser, chat.BotId, 1));

        Assert.Empty(await chat.Bot.UpdatesAsync());
        Assert.Equal(DeliveryState.NotDelivered, Assert.Single(await app.MessagesAsync()).Delivery);
    }

    [Fact]
    [Trait("Rule", "Q-10")]
    public async Task Q10_a_given_but_not_confirmed_update_is_not_given_again()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        Assert.Single(await chat.Bot.UpdatesAsync());

        await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=1"));

        Assert.Empty(await chat.Bot.UpdatesAsync());
    }

    [Fact]
    [Trait("Rule", "Q-10")]
    public async Task Q10_a_press_on_a_deleted_message_is_not_given()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        var question = await chat.BotSaysAsync("sure?", Buttons);
        await OkAsync(chat.PressAsync(question, "yes"));

        await OkAsync(DeleteAsync(chat.Browser, chat.BotId, question));

        Assert.Equal("/start", Assert.Single(await chat.Bot.UpdatesAsync()).Text());
        await ErrorAsync(HttpStatusCode.NotFound, "button_not_found", chat.PressAsync(question, "yes"));
    }

    [Fact]
    [Trait("Rule", "Q-10")]
    public async Task Q10_updates_of_others_and_later_messages_stay()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);
        var (bob, _) = await app.LoginAsync("Bob");
        await SaysAsync(bob, chat.BotId, "from Bob");
        await SaysAsync(chat.Browser, chat.BotId, "later");

        await OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=1"));

        Assert.Equal(["from Bob", "later"], (await chat.Bot.UpdatesAsync()).Select(u => u.Text()));
    }

    /// <summary>The user clears between the commit of a send or a press and its place in the queue (design.md, "Same-time cases").</summary>
    [Fact]
    [Trait("Rule", "Q-10")]
    public async Task Q10_a_clear_just_before_the_message_or_press_is_queued_still_wins()
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 2);
        var question = await chat.BotSaysAsync("sure?", Buttons);
        Assert.Single(await chat.Bot.UpdatesAsync());

        app.Queue().BeforeNextEnqueue = () => OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=2"));
        await OkAsync(chat.PressAsync(question, "yes"));
        Assert.Equal("yes", Assert.Single(await chat.Bot.UpdatesAsync()).GetProperty("callback").GetProperty("data").GetString());

        app.Queue().BeforeNextEnqueue = () => OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=3"));
        await OkAsync(chat.PressAsync(question, "yes"));
        app.Queue().BeforeNextEnqueue = () => OkAsync(ClearAsync(chat.Browser, chat.BotId, "up_to=4"));
        await SaysAsync(chat.Browser, chat.BotId, "never mind");

        // The first press is gone too: its message was cleared, and the bot had not confirmed it (Q-10).
        Assert.Empty(await chat.Bot.UpdatesAsync());
    }

    [Theory]
    [Trait("Rule", "Q-10")]
    [Trait("Rule", "REL-76")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Q10_a_waiting_reply_stays_and_loses_the_quote(bool byUser)
    {
        await using var app = await StartAsync();
        var chat = await ChatAsync(app, 2);
        await SaysAsync(chat.Browser, chat.BotId, "a reply", 2);

        (byUser ? await DeleteAsync(chat.Browser, chat.BotId, 2) : await chat.DeleteAsync(2)).EnsureSuccessStatusCode();

        var update = (await chat.Bot.UpdatesAsync()).Single(u => u.Text() == "a reply");
        Assert.False(update.GetProperty("message").TryGetProperty("reply_to", out _));
    }

    /// <summary>The bot takes a message at the moment the user clears the chat: the mark "received" must not bring the text back.</summary>
    [Fact]
    [Trait("Rule", "Q-10")]
    public async Task Q10_a_received_mark_after_a_delete_changes_nothing()
    {
        await using var app = await StartAsync();
        var chat = await Chat.StartAsync(app);

        // The delete is stored by hand, as the clear does it, while the mark waits for the chat.
        var updates = await WhileLockedAsync(chat,
            () => chat.Bot.GetAsync("/v1/updates?timeout=0", Cancel),
            connection => RunAsync(connection, $"DELETE FROM relay.messages WHERE bot_id = {chat.BotId} AND user_id = {chat.UserId}"));

        Assert.Equal(HttpStatusCode.OK, updates.StatusCode);
        Assert.Equal(0, await CountAsync(chat));
    }

    [Fact]
    [Trait("Rule", "Q-07")]
    public async Task Q07_deleted_messages_are_not_back_in_the_queue_after_a_restart()
    {
        var database = await postgres.NewDatabaseAsync();
        string token;
        await using (var before = RelayApp.Create(database, ("Relay:LatestCommandWins", "false")))
        {
            await before.ReadyAsync();
            var chat = await Chat.StartAsync(before);
            token = chat.Bot.DefaultRequestHeaders.Authorization!.Parameter!;
            Assert.Single(await chat.Bot.UpdatesAsync());
            await SaysAsync(chat.Browser, chat.BotId, "still pending");
            // The bot's own delete makes the same stub (REL-24).
            (await chat.DeleteAsync(1)).EnsureSuccessStatusCode();
            (await chat.DeleteAsync(2)).EnsureSuccessStatusCode();
        }

        await using var after = RelayApp.Create(database, ("Relay:LatestCommandWins", "false"));
        await after.ReadyAsync();

        Assert.Empty(await after.BotClient(token).UpdatesAsync());
        Assert.DoesNotContain(await after.MessagesAsync(), m => m.Delivery == DeliveryState.Pending);
    }

    [Fact]
    [Trait("Rule", "LIVE-02")]
    public async Task LIVE02_a_clear_is_one_event_for_every_device()
    {
        await using var app = await StartAsync(("Relay:StreamBufferSize", "5"));
        var (botId, token) = await app.AddBotAsync();
        var (phone, userId) = await app.LoginAsync(phone: "09121234567");
        var (laptop, _) = await app.LoginAsync(phone: "09121234567");
        await SaysAsync(phone, botId, "/start");
        for (var i = 2; i <= 20; i++) await app.BotClient(token).SendAsync(userId, $"text {i}");
        // The streams open after the old events are passed on, so the small buffer holds only the clear.
        for (var i = 0; i < 300 && await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM relay.outbox") > 0; i++)
            await Task.Delay(50, Cancel);
        using var first = await EventStreamReader.OpenAsync(phone);
        using var second = await EventStreamReader.OpenAsync(laptop);

        await OkAsync(ClearAsync(phone, botId, "up_to=20"));

        foreach (var stream in (EventStreamReader[])[first, second])
        {
            JsonElement message;
            do message = (await stream.NextMessageAsync()).GetProperty("message");
            while (message.GetProperty("text").GetString() != "");
            Assert.True(message.GetProperty("cleared").GetBoolean());
            Assert.Equal(20, message.GetProperty("id").GetInt64());
            Assert.True(await stream.IsQuietAsync(), "one event, and the stream is open");
        }
    }
}
