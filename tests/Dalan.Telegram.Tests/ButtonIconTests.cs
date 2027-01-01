using System.Text.Json;
using Dalan.Relay.Buttons;
using Dalan.Relay.Tests;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;

namespace Dalan.Telegram.Tests;

public class ButtonIconTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Rule", "TG-31")]
    [Trait("Rule", "TG-14")]
    public async Task TG31_inline_icons_survive_an_edit_and_a_press_in_both_clients()
    {
        var (app, bot, botId, token) = await TelegramBot.StartAsync(postgres);
        await using var lifetime = app;
        var (browser, user) = await app.LoginAsync();
        await app.UserSaysAsync(botId, user, "/start");
        var offset = Assert.Single(await bot.UpdatesAsync()).Id() + 1;
        static object Markup(string icon) => new
        {
            inline_keyboard = new[] { new[] { new { text = "Yes", callback_data = "y", icon, icon_only = true } } },
        };
        var sent = await bot.PostJsonAsync("sendMessage", new { chat_id = user, text = "pick", reply_markup = Markup("ok") });
        sent.IsOk();
        static JsonElement Button(JsonElement message) => message.GetProperty("reply_markup").GetProperty("inline_keyboard")[0][0];
        Assert.Equal("""{"text":"Yes","callback_data":"y","icon":"ok","icon_only":true}""", Button(sent.Result).GetRawText());
        var id = sent.Result.GetProperty("message_id").GetInt32();
        var edit = await bot.PostJsonAsync("editMessageReplyMarkup", new { chat_id = user, message_id = id, reply_markup = Markup("yes") });
        edit.IsOk();
        Assert.Equal("yes", Button(edit.Result).GetProperty("icon").GetString());
        var history = (await browser.HistoryAsync(botId))[^1];
        Assert.Equal(Button(edit.Result).GetRawText(), history.GetProperty("inline_keyboard")[0][0].GetRawText());

        await app.Services.GetRequiredService<ButtonPresses>().PressAsync(botId, user, id, "y", Cancel);
        var press = Assert.Single(await bot.UpdatesAsync($"timeout=0&offset={offset}")).GetProperty("callback_query");
        Assert.Equal(Button(edit.Result).GetRawText(), Button(press.GetProperty("message")).GetRawText());
        var client = new TelegramBotClient(new TelegramBotClientOptions(token, baseUrl: "http://localhost"), app.CreateClient());
        var query = Assert.Single(await client.GetUpdates(offset: (int)offset, timeout: 0, cancellationToken: Cancel)).CallbackQuery!;
        Assert.Equal(("y", id, user), (query.Data, query.Message!.Id, query.From.Id));
    }

    [Fact]
    [Trait("Rule", "TG-31")]
    [Trait("Rule", "TG-08")]
    public async Task TG31_reply_markup_as_text_keeps_the_name_and_the_reply_text()
    {
        var (app, bot, botId, _) = await TelegramBot.StartAsync(postgres);
        await using var lifetime = app;
        var (browser, user) = await app.LoginAsync();
        await app.UserSaysAsync(botId, user, "/start");
        var offset = Assert.Single(await bot.UpdatesAsync()).Id() + 1;
        const string markup = """{"keyboard":[[{"text":"Pull Requests","icon":"github","icon_only":true},"Help"]]}""";
        (await bot.PostJsonAsync("sendMessage", new { chat_id = user, text = "pick", reply_markup = markup })).IsOk();
        var message = (await browser.HistoryAsync(botId))[^1];
        Assert.True(message.TryGetProperty("reply_keyboard_options", out var options), message.ToString());
        Assert.Equal("""[["github",null]]""", options.GetProperty("icons").GetRawText());
        Assert.Equal("[[true,false]]", options.GetProperty("icon_only").GetRawText());
        await app.UserSaysAsync(botId, user, message.GetProperty("reply_keyboard")[0][0].GetString()!);
        Assert.Equal("Pull Requests", Assert.Single(await bot.UpdatesAsync($"timeout=0&offset={offset}")).Text());
    }

    [Theory]
    [Trait("Rule", "TG-31")]
    [InlineData("icon", "\"\"")]
    [InlineData("icon", "\"<svg>\\uD83D</svg>\"")]
    [InlineData("icon", "\"data:image/svg+xml;base64,AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\"")]
    [InlineData("icon", "123")]
    [InlineData("icon_only", "true")]
    [InlineData("icon_only", "1")]
    public async Task TG31_a_bad_field_is_named_and_nothing_is_saved(string field, string value)
    {
        var (app, bot, botId, _) = await TelegramBot.StartAsync(postgres);
        await using var lifetime = app;
        var user = await app.AddUserAsync("Sara", "sara");
        await app.UserSaysAsync(botId, user, "/start");
        foreach (var kind in (string[])["keyboard", "inline_keyboard"])
        {
            var action = kind == "keyboard" ? "" : ",\"callback_data\":\"y\"";
            // Send raw JSON so the test client does not decode an incomplete surrogate pair.
            var markup = $"{{\"{kind}\":[[{{\"text\":\"Yes\",\"{field}\":{value}{action}}}]]}}";
            var body = $$"""{"chat_id":{{user}},"text":"pick","reply_markup":{{markup}}}""";
            using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
            var answer = await bot.PostAsync("sendMessage", content);
            answer.IsError(400, "Bad Request");
            Assert.Contains(field, answer.Description, StringComparison.Ordinal);
        }
        Assert.Single(await app.MessagesAsync());
    }

    [Fact]
    [Trait("Rule", "TG-31")]
    public async Task TG31_an_emoji_id_is_ignored_and_the_old_json_is_unchanged()
    {
        var (app, bot, botId, _) = await TelegramBot.StartAsync(postgres);
        await using var lifetime = app;
        var user = await app.AddUserAsync("Sara", "sara");
        await app.UserSaysAsync(botId, user, "/start");
        var markup = new { inline_keyboard = new[] { new[] { new { text = "Yes", callback_data = "y", icon_custom_emoji_id = "5368324170671202286" } } } };
        var answer = await bot.PostJsonAsync("sendMessage", new { chat_id = user, text = "pick", reply_markup = markup });
        answer.IsOk();
        Assert.Equal("""{"inline_keyboard":[[{"text":"Yes","callback_data":"y"}]]}""", answer.Result.GetProperty("reply_markup").GetRawText());
    }
}
