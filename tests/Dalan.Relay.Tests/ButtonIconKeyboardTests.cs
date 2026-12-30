using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Identity.Contracts;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dalan.Relay.Tests;

/// <summary>An icon on a button, by its name (REL-79, REL-80, REL-17, REL-20). No test here has the picture: a message never needs it.</summary>
public class ButtonIconKeyboardTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);

    private static Task<HttpResponseMessage> PostAsync(Chat chat, object body) => chat.Bot.PostAsJsonAsync("/v1/messages", body, Cancel);

    private static async Task<JsonElement> OkAsync(Task<HttpResponseMessage> call)
    {
        var response = await call;
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {text}");
        return Json(text);
    }

    private static Task<JsonElement> InlineAsync(Chat chat, string rows, string text = "pick") =>
        OkAsync(PostAsync(chat, new { user_id = chat.UserId, text, inline_keyboard = Json(rows) }));

    private static Task<JsonElement> ReplyAsync(Chat chat, string rows, string text = "menu") =>
        OkAsync(PostAsync(chat, new { user_id = chat.UserId, text, reply_keyboard = Json(rows) }));

    private static long Id(JsonElement message) => message.GetProperty("id").GetInt64();

    private static string? Icon(JsonElement message) =>
        message.GetProperty("inline_keyboard")[0][0].TryGetProperty("icon", out var icon) ? icon.GetString() : null;

    /// <summary>The one JSON of a reply keyboard with icons.</summary>
    private static void HasReplyIcons(JsonElement message)
    {
        Assert.Equal("""[["Pull Requests","Help"]]""", message.GetProperty("reply_keyboard").GetRawText());
        Assert.True(message.TryGetProperty("reply_keyboard_options", out var options), $"no reply_keyboard_options: {message}");
        Assert.Equal("""[["github",null]]""", options.GetProperty("icons").GetRawText());
        Assert.Equal("[[true,false]]", options.GetProperty("icon_only").GetRawText());
    }

    private const string ReplyRows = """[[{"text":"Pull Requests","icon":"github","icon_only":true},"Help"]]""";

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-20")]
    public async Task REL79_inline_button_has_its_icon_in_the_answer_the_history_and_the_stream()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var stream = await EventStreamReader.OpenAsync(chat.Browser);

        var sent = await InlineAsync(chat,
            """[[{"text":"Pull Requests","icon":"github","callback_data":"prs"},{"text":"Refresh","icon":"refresh","icon_only":true,"callback_data":"r"}]]""");

        foreach (var message in new[] { sent, await chat.MessageAsync(Id(sent)), await stream.NextMessageAsync("pick") })
        {
            Assert.Equal(
                """[[{"text":"Pull Requests","callback_data":"prs","icon":"github"},{"text":"Refresh","callback_data":"r","icon":"refresh","icon_only":true}]]""",
                message.GetProperty("inline_keyboard").GetRawText());
        }
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-17")]
    public async Task REL79_reply_keyboard_keeps_its_rows_of_texts_and_the_options_have_the_icons()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var stream = await EventStreamReader.OpenAsync(chat.Browser);

        var sent = await ReplyAsync(chat, ReplyRows);

        HasReplyIcons(sent);
        HasReplyIcons(await chat.MessageAsync(Id(sent)));
        HasReplyIcons(await stream.NextMessageAsync("menu"));
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    public async Task REL79_icon_only_is_left_out_when_no_button_has_it()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var options = (await ReplyAsync(chat, """[["Help"],[{"text":"A","icon":"a","icon_only":false},{"text":"B","icon":null,"style":"danger"}]]"""))
            .GetProperty("reply_keyboard_options");

        Assert.Equal("""[[null],["a",null]]""", options.GetProperty("icons").GetRawText());
        Assert.Equal("""[[null],[null,"danger"]]""", options.GetProperty("styles").GetRawText());
        Assert.False(options.TryGetProperty("icon_only", out _));
    }

    [Theory]
    [Trait("Rule", "REL-79")]
    [InlineData("bad_keyboard", "\"icon\":\"GitHub\"")]
    [InlineData("bad_keyboard", "\"icon\":\"a b\"")]
    [InlineData("bad_keyboard", "\"icon\":\"-a\"")]
    [InlineData("bad_keyboard", "\"icon\":\"a\\n\"")]
    [InlineData("bad_keyboard", "\"icon\":\"a23456789012345678901234567890123\"")]
    [InlineData("bad_keyboard", "\"icon\":\"\"")]
    [InlineData("bad_keyboard", "\"icon_only\":true")]
    [InlineData("bad_request", "\"icon\":7")]
    [InlineData("bad_request", "\"icon\":\"github\",\"icon_only\":\"yes\"")]
    public async Task REL79_a_wrong_icon_field_is_400_and_nothing_is_stored(string code, string fields)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var reply = await PostAsync(chat, new { user_id = chat.UserId, text = "x", reply_keyboard = Json($$"""[[{"text":"A",{{fields}}}]]""") });
        var inline = await PostAsync(chat, new { user_id = chat.UserId, text = "x", inline_keyboard = Json($$"""[[{"text":"A","callback_data":"a",{{fields}}}]]""") });

        foreach (var response in new[] { reply, inline })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(code, await response.ErrorCodeAsync());
        }

        Assert.Single(await app.MessagesAsync());
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-17")]
    [Trait("Rule", "REL-20")]
    public async Task REL79_the_json_of_a_bot_with_no_icon_is_the_same_as_before()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var stream = await EventStreamReader.OpenAsync(chat.Browser);

        var plain = await ReplyAsync(chat, """[["Yes",{"text":"No"}]]""", "plain");
        var styled = await OkAsync(PostAsync(chat, new
        {
            user_id = chat.UserId, text = "styled", reply_keyboard = Json("""[["Yes",{"text":"No","style":"danger"}]]"""), reply_keyboard_resize = true,
        }));
        var inline = await InlineAsync(chat, """[[{"text":"Yes","callback_data":"y","style":"danger"},{"text":"Site","url":"https://dalanet.ir"}]]""", "inline");

        foreach (var message in new[] { plain, await chat.MessageAsync(Id(plain)), await stream.NextMessageAsync("plain") })
        {
            Assert.Equal("""[["Yes","No"]]""", message.GetProperty("reply_keyboard").GetRawText());
            Assert.False(message.TryGetProperty("reply_keyboard_options", out _));
        }

        foreach (var message in new[] { styled, await chat.MessageAsync(Id(styled)), await stream.NextMessageAsync("styled") })
        {
            Assert.Equal("""{"persistent":false,"resize":true,"one_time":false,"styles":[[null,"danger"]]}""",
                message.GetProperty("reply_keyboard_options").GetRawText());
        }

        foreach (var message in new[] { inline, await chat.MessageAsync(Id(inline)), await stream.NextMessageAsync("inline") })
        {
            Assert.Equal("""[[{"text":"Yes","callback_data":"y","style":"danger"},{"text":"Site","url":"https://dalanet.ir"}]]""",
                message.GetProperty("inline_keyboard").GetRawText());
        }
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    public async Task REL79_a_message_of_the_old_program_reads_edits_and_clears_as_before()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        // The content exactly as the program before this change wrote it.
        await PostgresServer.ExecuteAsync(app.ConnectionString, $$$"""
            INSERT INTO relay.messages (bot_id, user_id, seq, version, direction, content, created_at, pinned, deleted) VALUES
            ({{{chat.BotId}}}, {{{chat.UserId}}}, 2, 2, 1, '{"File": null, "Text": "old", "ReplyTo": null, "Entities": [], "ReplyKeyboard": {"Rows": [{"Styles": null, "Buttons": ["Yes", "No"]}], "Resize": false, "OneTime": false, "Persistent": false}, "InlineKeyboard": null}', now(), false, false),
            ({{{chat.BotId}}}, {{{chat.UserId}}}, 3, 3, 1, '{"File": null, "Text": "pick", "ReplyTo": null, "Entities": [], "ReplyKeyboard": null, "InlineKeyboard": {"Rows": [{"Buttons": [{"Url": null, "Data": "y", "Text": "Yes", "Style": null, "SwitchQuery": null}]}]}}', now(), false, false);
            UPDATE relay.memberships SET last_seq = 3, last_version = 3 WHERE bot_id = {{{chat.BotId}}} AND user_id = {{{chat.UserId}}};
            """);

        Assert.Equal("""[["Yes","No"]]""", (await chat.MessageAsync(2)).GetProperty("reply_keyboard").GetRawText());
        Assert.False((await chat.MessageAsync(2)).TryGetProperty("reply_keyboard_options", out _));
        Assert.Equal("""[[{"text":"Yes","callback_data":"y"}]]""", (await chat.MessageAsync(3)).GetProperty("inline_keyboard").GetRawText());
        Assert.Equal("github", Icon(await OkAsync(chat.EditAsync(3, new { inline_keyboard = Json("""[[{"text":"Yes","callback_data":"y","icon":"github"}]]""") }))));
        var stub = await OkAsync(chat.Browser.DeleteAsync($"/api/bots/{chat.BotId}/messages?up_to=3", Cancel));
        Assert.Equal("""[["Yes","No"]]""", stub.GetProperty("reply_keyboard").GetRawText());
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    public async Task REL79_an_edit_of_only_the_icon_is_a_change()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var id = Id(await InlineAsync(chat, """[[{"text":"PRs","callback_data":"prs","icon":"github"}]]"""));
        var gitlab = Json("""[[{"text":"PRs","callback_data":"prs","icon":"gitlab"}]]""");

        Assert.Equal("gitlab", Icon(await OkAsync(chat.EditAsync(id, new { inline_keyboard = gitlab }))));
        var same = await chat.EditAsync(id, new { inline_keyboard = gitlab });
        Assert.Equal("not_modified", await same.ErrorCodeAsync());
        Assert.Equal("gitlab", Icon(await OkAsync(chat.EditAsync(id, new { text = "new text", inline_keyboard = gitlab }))));

        // Only the look: with the text, then alone.
        await OkAsync(chat.EditAsync(id, new { inline_keyboard = Json("""[[{"text":"PRs","callback_data":"prs","icon":"gitlab","icon_only":true}]]""") }));
        var shown = await chat.MessageAsync(id);
        Assert.Equal("new text", shown.GetProperty("text").GetString());
        Assert.True(shown.GetProperty("inline_keyboard")[0][0].GetProperty("icon_only").GetBoolean());
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-75")]
    [Trait("Rule", "REL-76")]
    public async Task REL79_the_icons_stay_after_a_blanked_quote_a_pin_and_a_clear()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var target = await chat.BotSaysAsync("secret");
        var reply = Id(await OkAsync(PostAsync(chat, new
        {
            user_id = chat.UserId, text = "answer", reply_to = target, reply_keyboard = Json(ReplyRows),
            inline_keyboard = Json("""[[{"text":"PRs","callback_data":"prs","icon":"github"}]]"""),
        })));

        (await chat.DeleteAsync(target)).EnsureSuccessStatusCode();
        (await chat.PinAsync(reply)).EnsureSuccessStatusCode();

        var kept = await chat.MessageAsync(reply);
        Assert.True(kept.GetProperty("reply_to").GetProperty("deleted").GetBoolean());
        HasReplyIcons(kept);
        Assert.Equal("github", Icon(kept));
        HasReplyIcons(await OkAsync(chat.Browser.DeleteAsync($"/api/bots/{chat.BotId}/messages?up_to={reply}", Cancel)));
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-55")]
    public async Task REL79_the_icons_stay_after_an_account_merge()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        await ReplyAsync(chat, ReplyRows);
        await InlineAsync(chat, """[[{"text":"PRs","callback_data":"prs","icon":"github"}]]""");
        var (kept, keptId) = await app.LoginAsync("Kept");
        await kept.SayAsync(chat.BotId, "/start");

        foreach (var listener in app.Services.GetServices<IUserMergeListener>()) await listener.UserMergedAsync(chat.UserId, keptId, Cancel);

        var history = await kept.HistoryAsync(chat.BotId);
        HasReplyIcons(history.Single(m => m.GetProperty("text").GetString() == "menu"));
        Assert.Equal("github", Icon(history.Single(m => m.GetProperty("text").GetString() == "pick")));
    }

    [Fact]
    [Trait("Rule", "REL-80")]
    public async Task REL80_an_unknown_name_is_stored_and_its_button_works()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var start = await chat.Bot.UpdatesAsync();
        await chat.Bot.UpdatesAsync($"timeout=0&offset={start[^1].Id() + 1}");

        var id = Id(await InlineAsync(chat, """[[{"text":"PRs","callback_data":"prs","icon":"nothere"}]]"""));

        Assert.Equal("nothere", Icon(await chat.MessageAsync(id)));
        (await chat.PressAsync(id, "prs")).EnsureSuccessStatusCode();
        var callback = Assert.Single(await chat.Bot.UpdatesAsync()).GetProperty("callback");
        Assert.Equal("prs", callback.GetProperty("data").GetString());
        Assert.Equal("nothere", Icon(callback.GetProperty("message")));
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    public async Task REL79_a_form_with_a_file_takes_icons_too()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var form = new MultipartFormDataContent
        {
            { new StringContent(chat.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture)), "user_id" },
            { new StringContent("document"), "kind" },
            { new StringContent(ReplyRows), "reply_keyboard" },
            { new ByteArrayContent([1, 2, 3]), "file", "a.bin" },
        };

        HasReplyIcons(await OkAsync(chat.Bot.PostAsync("/v1/messages", form, Cancel)));
    }
}
