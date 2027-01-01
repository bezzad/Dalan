using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Relay.Buttons;
using Dalan.Relay.Tests;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;

namespace Dalan.Telegram.Tests;

/// <summary>m406: a bot's own SVG on a button, through the Telegram door (TG-31, TG-32).</summary>
public class SvgIconTests(PostgresServer postgres)
{
    private const string SvgA = """<svg xmlns="http://www.w3.org/2000/svg" viewBox='0 0 24 24'><title>تازه‌سازی "٪" 😀 &amp;</title><path d="M3 12h1"/></svg>""";
    private const string SvgB = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path d="M21 3v5h-5"/></svg>""";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>A bot, its token, and a user who started it.</summary>
    private sealed record World(DalanApp App, TelegramBot Bot, string Token, long BotId, HttpClient Browser, long User) : IAsyncDisposable
    {
        public static async Task<World> StartAsync(PostgresServer postgres)
        {
            var (app, bot, botId, token) = await TelegramBot.StartAsync(postgres);
            var (browser, user) = await app.LoginAsync();
            await app.UserSaysAsync(botId, user, "/start");
            return new World(app, bot, token, botId, browser, user);
        }

        public Task<Answer> SendAsync(object markup) => Bot.PostJsonAsync("sendMessage", new { chat_id = User, text = "pick", reply_markup = markup });

        public async Task<JsonElement> NewestAsync() => (await Browser.HistoryAsync(BotId))[^1];

        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static object Button(string icon, string data = "a") => new { text = "A", icon, callback_data = data };

    private static object[][] Row(params object[] buttons) => [buttons];

    private static JsonElement Markup(Answer answer)
    {
        answer.IsOk();
        return answer.Result.GetProperty("reply_markup");
    }

    /// <summary>The SVG of an inline button of an object that has "inline_keyboard" and "icons"; null for the text.</summary>
    private static string? Shown(JsonElement keyboard, int button = 0) =>
        keyboard.TryGetProperty("icons", out var icons)
        && icons.TryGetProperty(keyboard.GetProperty("inline_keyboard")[0][button].GetProperty("icon").GetString()!, out var svg) ? svg.GetString() : null;

    private static int IconCount(JsonElement owner) => owner.TryGetProperty("icons", out var icons) ? icons.EnumerateObject().Count() : 0;

    [Fact]
    [Trait("Rule", "TG-31")]
    public async Task TG31_an_svg_on_a_button_of_both_keyboards()
    {
        await using var world = await World.StartAsync(postgres);

        var inline = Markup(await world.SendAsync(new { inline_keyboard = Row(Button(SvgA)) }));
        Assert.Equal((SvgA, SvgA), (Shown(inline), Shown(await world.NewestAsync())));

        (await world.SendAsync(new { keyboard = Row(new { text = "Refresh", icon = SvgB, icon_only = true }, "Help") })).IsOk();
        var reply = await world.NewestAsync();
        Assert.Equal("""[["1",null]]""", reply.GetProperty("reply_keyboard_options").GetProperty("icons").GetRawText());
        Assert.Equal("[[true,false]]", reply.GetProperty("reply_keyboard_options").GetProperty("icon_only").GetRawText());
        Assert.Equal(SvgB, reply.GetProperty("icons").GetProperty("1").GetString());
    }

    [Fact]
    [Trait("Rule", "TG-31")]
    public async Task TG31_an_svg_one_byte_over_the_limit_names_the_field_and_the_limit()
    {
        await using var world = await World.StartAsync(postgres);
        static string Of(int bytes, int mark = 0) => $"<svg>{mark}" + new string('a', bytes - 12) + "</svg>";

        var one = await world.SendAsync(new { inline_keyboard = Row(Button(Of((64 * 1024) + 1))) });
        static object Menu(int extra) => new
        {
            keyboard = Row(Button(Of(64 * 1024, 1)), Button(Of(64 * 1024, 2)), Button(Of(64 * 1024, 3)),
                Button(Of(32 * 1024, 4)), Button(Of((32 * 1024) + extra, 5))),
        };
        var all = await world.SendAsync(Menu(1));

        one.IsError(400, "Bad Request: icon is too big");
        Assert.Contains("64 KB", one.Description, StringComparison.Ordinal);
        all.IsError(400, "Bad Request: icons are too big");
        Assert.Contains("256 KB", all.Description, StringComparison.Ordinal);
        Assert.Single(await world.App.MessagesAsync());
        (await world.SendAsync(Menu(0))).IsOk();
        Assert.Equal(5, IconCount(await world.NewestAsync()));
        Assert.Equal(Of(64 * 1024), Shown(Markup(await world.SendAsync(new { inline_keyboard = Row(Button(Of(64 * 1024))) }))));
    }

    [Fact]
    [Trait("Rule", "TG-31")]
    public async Task TG31_a_name_of_the_old_way_is_kept_with_no_picture()
    {
        await using var world = await World.StartAsync(postgres);

        var markup = Markup(await world.SendAsync(new { inline_keyboard = Row(Button("Git Hub")) }));

        Assert.Equal("""{"inline_keyboard":[[{"text":"A","callback_data":"a","icon":"Git Hub"}]]}""", markup.GetRawText());
    }

    [Fact]
    [Trait("Rule", "TG-32")]
    public async Task TG32_two_buttons_share_an_svg_and_it_comes_back_once()
    {
        await using var world = await World.StartAsync(postgres);

        var markup = Markup(await world.SendAsync(new { inline_keyboard = Row(Button("r"), Button("r", "b")), icons = new { r = SvgA, unused = SvgB } }));

        Assert.Equal((SvgA, SvgA, 1), (Shown(markup), Shown(markup, 1), IconCount(markup)));
        Assert.Equal("r", markup.GetProperty("inline_keyboard")[0][1].GetProperty("icon").GetString());
    }

    [Theory]
    [Trait("Rule", "TG-32")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"r":7}""")]
    public async Task TG32_icons_of_a_wrong_shape_is_400_and_names_the_field(string icons)
    {
        await using var world = await World.StartAsync(postgres);
        var given = JsonElement.Parse(icons);

        foreach (var answer in new[]
        {
            await world.SendAsync(new { inline_keyboard = Row(Button("r")), icons = given }),
            await world.SendAsync(new { keyboard = Row(new { text = "A", icon = "r" }), icons = given }),
        })
        {
            answer.IsError(400, "Bad Request");
            Assert.Contains("icons", answer.Description, StringComparison.Ordinal);
        }

        Assert.Single(await world.App.MessagesAsync());
    }

    [Fact]
    [Trait("Rule", "TG-32")]
    public async Task TG32_a_photo_form_takes_icons_and_the_three_edits_take_back_what_came()
    {
        await using var world = await World.StartAsync(postgres);
        var markup = JsonSerializer.Serialize(new { inline_keyboard = Row(Button("r"), Button(SvgB, "b")), icons = new { r = SvgA } });
        using var form = new MultipartFormDataContent
        {
            { new StringContent(world.User.ToString(CultureInfo.InvariantCulture)), "chat_id" },
            { new StringContent(markup), "reply_markup" },
            { new ByteArrayContent([1, 2, 3]), "photo", "a.png" },
        };

        var photo = await world.Bot.PostAsync("sendPhoto", form);
        var given = Markup(photo);
        Assert.Equal((SvgA, SvgB), (Shown(given), Shown(given, 1)));
        var photoId = photo.Result.GetProperty("message_id").GetInt64();
        var caption = Markup(await world.Bot.PostJsonAsync("editMessageCaption",
            new { chat_id = world.User, message_id = photoId, caption = "new", reply_markup = given }));
        Assert.Equal(given.GetRawText(), caption.GetRawText());

        var textId = (await world.SendAsync(given)).Result.GetProperty("message_id").GetInt64();
        var text = Markup(await world.Bot.PostJsonAsync("editMessageText",
            new { chat_id = world.User, message_id = textId, text = "new", reply_markup = given }));
        Assert.Equal(given.GetRawText(), text.GetRawText());

        object[] more = [.. given.GetProperty("inline_keyboard")[0].EnumerateArray(), Button("r", "c")];
        var buttons = Markup(await world.Bot.PostJsonAsync("editMessageReplyMarkup",
            new { chat_id = world.User, message_id = textId, reply_markup = new { inline_keyboard = Row(more), icons = given.GetProperty("icons") } }));
        Assert.Equal((SvgA, SvgB, SvgA), (Shown(buttons), Shown(buttons, 1), Shown(buttons, 2)));
        Assert.Equal(2, IconCount(buttons));
    }

    [Fact]
    [Trait("Rule", "TG-32")]
    [Trait("Rule", "TG-31")]
    [Trait("Rule", "TG-12")]
    public async Task TG32_a_press_shows_only_the_svgs_of_the_inline_buttons_and_the_library_reads_it()
    {
        await using var world = await World.StartAsync(postgres);
        var offset = (int)Assert.Single(await world.Bot.UpdatesAsync()).Id() + 1;
        var sent = await world.App.BotClient(world.Token).PostAsJsonAsync("/v1/messages",
            new { user_id = world.User, text = "pick", inline_keyboard = Row(Button(SvgA)), reply_keyboard = Row(new { text = "B", icon = SvgB }) }, Cancel);
        sent.EnsureSuccessStatusCode();
        var id = (await sent.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetInt64();
        Assert.Equal(2, IconCount(await world.NewestAsync()));

        await world.App.Services.GetRequiredService<ButtonPresses>().PressAsync(world.BotId, world.User, id, "a", Cancel);

        var press = Assert.Single(await world.Bot.UpdatesAsync($"timeout=0&offset={offset}")).GetProperty("callback_query");
        var markup = press.GetProperty("message").GetProperty("reply_markup");
        Assert.Equal((SvgA, 1), (Shown(markup), IconCount(markup)));
        var client = new TelegramBotClient(new TelegramBotClientOptions(world.Token, baseUrl: "http://localhost"), world.App.CreateClient());
        var query = Assert.Single(await client.GetUpdates(offset: offset, timeout: 0, cancellationToken: Cancel)).CallbackQuery!;
        Assert.Equal(("a", (int)id, world.User), (query.Data, query.Message!.Id, query.From.Id));
        Assert.Equal("A", Assert.Single(Assert.Single(query.Message.ReplyMarkup!.InlineKeyboard)).Text);
    }
}
