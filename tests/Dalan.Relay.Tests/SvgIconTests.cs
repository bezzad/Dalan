using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dalan.Identity.Contracts;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dalan.Relay.Tests;

/// <summary>m406: a bot sends its own SVG on a button, with only its token (REL-79, REL-82 to REL-85, REL-88).</summary>
public class SvgIconTests(PostgresServer postgres)
{
    private static readonly string SvgA = Svg("M3 12a9 9 0 0 1 9-9");
    private static readonly string SvgB = Svg("M21 3v5h-5");
    private static readonly string SvgC = Svg("M8 16H3v5");

    /// <summary>More calls than the limits of one second: the clock of a test stands still.</summary>
    private static readonly (string, string)[] ManyCalls =
        [("Relay:BotRequestLimit", "100000"), ("Relay:UserRequestLimit", "100000"), ("Dalan:IpRequestLimit", "100000")];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Quotes of both kinds, Persian, an emoji, an entity and a backslash: all must come back as they went.</summary>
    private static string Svg(string path) =>
        $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox='0 0 24 24' stroke="currentColor"><title>تازه‌سازی "٪" 😀 &amp; \n</title><path d="{path}"/></svg>""";

    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);

    private static object Button(string icon, string data = "a", string text = "A") => new { text, icon, callback_data = data };

    private static object[][] Row(params object[] buttons) => [buttons];

    private static Dictionary<string, string> Icons(params (string Key, string Svg)[] icons) => icons.ToDictionary(i => i.Key, i => i.Svg);

    private static Task<HttpResponseMessage> PostAsync(Chat chat, object fields)
    {
        var body = JsonSerializer.SerializeToNode(fields)!.AsObject();
        body["user_id"] = chat.UserId;
        body["text"] ??= "pick";
        return chat.Bot.PostAsJsonAsync("/v1/messages", body, Cancel);
    }

    private static async Task<JsonElement> OkAsync(Task<HttpResponseMessage> call)
    {
        var response = await call;
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {text[..Math.Min(text.Length, 500)]}");
        return Json(text);
    }

    private static Task<JsonElement> SendAsync(Chat chat, object fields) => OkAsync(PostAsync(chat, fields));

    private static async Task<string> RefusedAsync(string code, Task<HttpResponseMessage> call)
    {
        var response = await call;
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{(int)response.StatusCode}: {text[..Math.Min(text.Length, 500)]}");
        var body = Json(text);
        Assert.True(code == body.GetProperty("error").GetString(), $"expected {code}: {text}");
        return body.GetProperty("message").GetString()!;
    }

    private static long Id(JsonElement message) => message.GetProperty("id").GetInt64();

    private static JsonElement Inline(JsonElement message, int button = 0) => message.GetProperty("inline_keyboard")[0][button];

    /// <summary>The message's "icons"; empty when the field is left out.</summary>
    private static Dictionary<string, string> IconsOf(JsonElement message)
    {
        if (!message.TryGetProperty("icons", out var icons)) return [];
        Assert.NotEmpty(icons.EnumerateObject());
        return icons.EnumerateObject().ToDictionary(i => i.Name, i => i.Value.GetString()!);
    }

    /// <summary>What an inline button shows: its SVG, or null for its text.</summary>
    private static string? Shown(JsonElement message, int button = 0) =>
        Inline(message, button).TryGetProperty("icon", out var icon) ? IconsOf(message).GetValueOrDefault(icon.GetString()!) : null;

    private static string? ShownInReply(JsonElement message, int button = 0) =>
        IconsOf(message).GetValueOrDefault(message.GetProperty("reply_keyboard_options").GetProperty("icons")[0][button].GetString()!);

    /// <summary>The stored content of the chat's messages as text, to see that nothing else is left in a row.</summary>
    private static Task<string> StoredAsync(Chat chat, long id) => PostgresServer.ScalarAsync<string>(chat.App.ConnectionString,
        $"SELECT content::text FROM relay.messages WHERE bot_id = {chat.BotId} AND user_id = {chat.UserId} AND seq = {id}");

    // ---- REL-79: an SVG on a button ----

    [Fact]
    [Trait("Rule", "REL-79")]
    public async Task REL79_an_svg_on_an_inline_button_is_in_the_answer_the_history_and_the_stream()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var stream = await EventStreamReader.OpenAsync(chat.Browser);

        var sent = await SendAsync(chat, new { inline_keyboard = Row(Button(SvgA, "r", "Refresh")) });

        foreach (var message in new[] { sent, await chat.MessageAsync(Id(sent)), await stream.NextMessageAsync("pick") })
        {
            Assert.Equal("""[[{"text":"Refresh","callback_data":"r","icon":"1"}]]""", message.GetProperty("inline_keyboard").GetRawText());
            Assert.Equal(Icons(("1", SvgA)), IconsOf(message));
        }
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-17")]
    public async Task REL79_an_svg_on_a_reply_button_keeps_the_rows_of_texts()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var sent = await SendAsync(chat, new { reply_keyboard = Row(new { text = "Refresh", icon = SvgA, icon_only = true }, "Help") });

        foreach (var message in new[] { sent, await chat.MessageAsync(Id(sent)) })
        {
            Assert.Equal("""[["Refresh","Help"]]""", message.GetProperty("reply_keyboard").GetRawText());
            Assert.Equal("""{"persistent":false,"resize":false,"one_time":false,"icons":[["1",null]],"icon_only":[[true,false]]}""",
                message.GetProperty("reply_keyboard_options").GetRawText());
            Assert.Equal(Icons(("1", SvgA)), IconsOf(message));
        }
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-82")]
    public async Task REL79_a_form_with_a_file_takes_svgs_and_the_icons_field()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var form = Form(chat, ("inline_keyboard", JsonSerializer.Serialize(Row(Button(SvgA), Button("r")))),
            ("icons", JsonSerializer.Serialize(Icons(("r", SvgB)))));
        form.Add(new ByteArrayContent(TestPng.Solid(4, 4, (1, 2, 3, 255))), "file", "a.png");

        var sent = await OkAsync(chat.Bot.PostAsync("/v1/messages", form, Cancel));

        var shown = await chat.MessageAsync(Id(sent));
        Assert.Equal("photo", shown.GetProperty("file").GetProperty("kind").GetString());
        Assert.Equal((SvgA, SvgB), (Shown(shown), Shown(shown, 1)));
    }

    private static MultipartFormDataContent Form(Chat chat, params (string Name, string Value)[] fields)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(chat.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture)), "user_id" },
            { new StringContent("photo"), "kind" },
        };
        foreach (var (name, value) in fields) form.Add(new StringContent(value), name);
        return form;
    }

    [Theory]
    [Trait("Rule", "REL-82")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"r":7}""")]
    [InlineData("""{"r":""")]
    public async Task REL82_a_form_with_wrong_icons_is_400_and_names_the_field(string icons)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var form = Form(chat, ("text", "x"), ("icons", icons));

        Assert.Contains("icons", await RefusedAsync("bad_request", chat.Bot.PostAsync("/v1/messages", form, Cancel)), StringComparison.Ordinal);
        Assert.Single(await app.MessagesAsync());
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    public async Task REL79_a_form_field_over_its_size_is_400()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var body = new StringContent($"user_id={chat.UserId}&text=x&icons={new string('a', (4 * 1024 * 1024) + 1)}", Encoding.UTF8, "application/x-www-form-urlencoded");

        Assert.NotEmpty(await RefusedAsync("bad_request", chat.Bot.PostAsync("/v1/messages", body, Cancel)));
        Assert.Single(await app.MessagesAsync());
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    public async Task REL79_a_file_as_an_editor_saves_it_is_an_svg()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var file = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!-- Made by an editor -->
            <!DOCTYPE svg PUBLIC "-//W3C//DTD SVG 1.1//EN" "http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd">
            {SvgA}
            """;

        var sent = await SendAsync(chat, new { inline_keyboard = Row(Button($"\uFEFF{file}\r\n\n"), Button("\uFEFF k \n")), icons = Icons(("k", $"\uFEFF\n{SvgB}\n")) });

        Assert.Equal((file, SvgB), (Shown(sent), Shown(sent, 1)));
        Assert.Equal("k", Inline(sent, 1).GetProperty("icon").GetString());
    }

    [Theory]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-84")]
    [InlineData("bad_request", "icon", "\"icon\":7")]
    [InlineData("bad_request", "icon", "\"icon\":{\"svg\":\"<svg/>\"}")]
    [InlineData("bad_request", "icon_only", "\"icon\":\"<svg/>\",\"icon_only\":1")]
    [InlineData("bad_request", "icon_only", "\"icon\":\"<svg/>\",\"icon_only\":null")]
    [InlineData("bad_keyboard", "icon", "\"icon\":\"\"")]
    [InlineData("bad_keyboard", "icon", "\"icon\":\" \\n\\uFEFF\"")]
    [InlineData("bad_keyboard", "icon", "\"icon\":\"<svg>\\u0000</svg>\"")]
    [InlineData("bad_keyboard", "icon", "\"icon\":\"a\\u0000\"")]
    [InlineData("bad_keyboard", "icon", "\"icon\":\"<svg>\\uD83D</svg>\"")]
    [InlineData("bad_keyboard", "icon_only", "\"icon_only\":true")]
    [InlineData("bad_keyboard", "text of the SVG", "\"icon\":\"a2345678901234567890123456789012345678901234567890123456789012345\"")]
    public async Task REL79_a_wrong_icon_is_400_names_the_field_and_nothing_is_stored(string code, string named, string fields)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var old = Id(await SendAsync(chat, new { text = "old" }));
        // Raw text: a serializer would repair half a surrogate pair.
        StringContent Body(string rest) => new($$"""{"user_id":{{chat.UserId}},"text":"x",{{rest}}}""", Encoding.UTF8, "application/json");
        var inline = $$"""
            "inline_keyboard":[[{"text":"A","callback_data":"a",{{fields}}}]]
            """;
        var reply = $$"""
            "reply_keyboard":[[{"text":"A",{{fields}}}]]
            """;

        Task<HttpResponseMessage>[] calls =
        [
            chat.Bot.PostAsync("/v1/messages", Body(reply), Cancel),
            chat.Bot.PostAsync("/v1/messages", Body(inline), Cancel),
            chat.Bot.PatchAsync($"/v1/messages/{chat.UserId}/{old}", Body(inline), Cancel),
        ];

        foreach (var call in calls) Assert.Contains(named, await RefusedAsync(code, call), StringComparison.Ordinal);
        Assert.Equal(["/start", "old"], (await app.MessagesAsync()).Select(m => m.Content.Text));
        Assert.Null((await app.MessagesAsync())[^1].EditedAt);
    }

    [Theory]
    [Trait("Rule", "REL-79")]
    [InlineData("<svg><script>x</script>")]
    [InlineData("<not an svg")]
    [InlineData("<svg onload=\"x()\"><image href=\"https://example.com/a.png\"/></svg>")]
    public async Task REL79_the_server_does_not_judge_the_drawing(string svg)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var sent = await SendAsync(chat, new { inline_keyboard = Row(Button(svg)) });

        Assert.Equal(svg, Shown(sent));
        Assert.Equal(svg, Shown(await chat.MessageAsync(Id(sent))));
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    public async Task REL79_the_whole_answer_to_an_old_bot_is_the_same_byte_for_byte()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var response = await PostAsync(chat, new { inline_keyboard = Row(new { text = "Yes", callback_data = "y" }), reply_keyboard = Row("Help") });

        Assert.Equal(
            $$"""{"id":2,"user_id":{{chat.UserId}},"text":"pick","date":"2026-11-16T12:00:00+00:00","reply_keyboard":[["Help"]],"inline_keyboard":[[{"text":"Yes","callback_data":"y"}]]}""",
            await response.Content.ReadAsStringAsync(Cancel));
        Assert.DoesNotContain("icon", (await chat.PageAsync()).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    public async Task REL79_an_edit_of_only_the_svg_then_of_only_the_text()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var id = Id(await SendAsync(chat, new { inline_keyboard = Row(Button(SvgA)) }));

        var first = await OkAsync(chat.EditAsync(id, new { inline_keyboard = Row(Button(SvgB)) }));
        var second = await OkAsync(chat.EditAsync(id, new { text = "new", inline_keyboard = Row(Button(SvgB)) }));

        Assert.Equal((SvgB, SvgB), (Shown(first), Shown(second)));
        var shown = await chat.MessageAsync(id);
        Assert.Equal(("new", SvgB), (shown.GetProperty("text").GetString(), Shown(shown)));
        Assert.Single(IconsOf(shown));
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-74")]
    public async Task REL79_a_message_the_user_deletes_keeps_only_the_svgs_of_its_reply_keyboard()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var id = Id(await SendAsync(chat, new { inline_keyboard = Row(Button(SvgA)), reply_keyboard = Row(new { text = "B", icon = SvgB }) }));

        var stub = await OkAsync(chat.Browser.DeleteAsync($"/api/bots/{chat.BotId}/messages/{id}", Cancel));

        Assert.Equal(SvgB, ShownInReply(stub));
        Assert.Single(IconsOf(stub));
        Assert.DoesNotContain("M3 12a9", await StoredAsync(chat, id), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-24")]
    public async Task REL79_a_message_the_bot_deletes_keeps_no_svg()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var id = Id(await SendAsync(chat, new { inline_keyboard = Row(Button(SvgA)), reply_keyboard = Row(new { text = "B", icon = SvgB }) }));
        Assert.Contains("M3 12a9", await StoredAsync(chat, id), StringComparison.Ordinal);

        (await chat.DeleteAsync(id)).EnsureSuccessStatusCode();

        Assert.DoesNotContain("<svg", await StoredAsync(chat, id), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-75")]
    public async Task REL79_a_clear_keeps_the_svgs_of_the_reply_keyboard_that_stays()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        await SendAsync(chat, new { inline_keyboard = Row(Button(SvgA)), reply_keyboard = Row(new { text = "B", icon = SvgB }) });
        var last = Id(await SendAsync(chat, new { inline_keyboard = Row(Button(SvgC)) }));

        var stub = await OkAsync(chat.Browser.DeleteAsync($"/api/bots/{chat.BotId}/messages?up_to={last}", Cancel));

        foreach (var message in new[] { stub, await chat.MessageAsync(last) })
        {
            Assert.Equal(SvgB, ShownInReply(message));
            Assert.Single(IconsOf(message));
        }

        Assert.Single((await StoredAsync(chat, last)).Split("<svg")[1..]);
    }

    [Fact]
    [Trait("Rule", "REL-79")]
    [Trait("Rule", "REL-76")]
    [Trait("Rule", "REL-55")]
    public async Task REL79_the_svgs_stay_after_a_quote_a_blanked_quote_a_pin_and_an_account_merge()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var target = Id(await SendAsync(chat, new { text = "secret", inline_keyboard = Row(Button(SvgC)) }));
        var id = Id(await SendAsync(chat, new
        {
            text = "answer", reply_to = target, inline_keyboard = Row(Button(SvgA)), reply_keyboard = Row(new { text = "B", icon = SvgB }),
        }));
        // The quote has no keyboard, so it has no SVG either.
        Assert.DoesNotContain("M8 16H3v5", await StoredAsync(chat, id), StringComparison.Ordinal);
        (await chat.DeleteAsync(target)).EnsureSuccessStatusCode();
        (await chat.PinAsync(id)).EnsureSuccessStatusCode();
        var page = await chat.PageAsync();
        var blanked = page.GetProperty("messages").EnumerateArray().Single(m => Id(m) == id);
        foreach (var message in new[] { blanked, page.GetProperty("pinned") }) Assert.Equal((SvgA, SvgB), (Shown(message), ShownInReply(message)));

        var (kept, keptId) = await app.LoginAsync("Kept");
        await kept.SayAsync(chat.BotId, "/start");
        foreach (var listener in app.Services.GetServices<IUserMergeListener>()) await listener.UserMergedAsync(chat.UserId, keptId, Cancel);

        var merged = (await kept.HistoryAsync(chat.BotId)).Single(m => m.GetProperty("text").GetString() == "answer");
        Assert.Equal((SvgA, SvgB), (Shown(merged), ShownInReply(merged)));
    }

    // ---- REL-82: one SVG written once ----

    [Fact]
    [Trait("Rule", "REL-82")]
    public async Task REL82_both_keyboards_share_a_key_and_a_press_carries_it()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var stream = await EventStreamReader.OpenAsync(chat.Browser);
        var offset = (await chat.Bot.UpdatesAsync())[^1].Id() + 1;

        var sent = await SendAsync(chat, new
        {
            icons = Icons(("r", SvgA)), inline_keyboard = Row(Button("r")), reply_keyboard = Row(new { text = "Refresh", icon = "r" }),
        });

        (await chat.PressAsync(Id(sent), "a")).EnsureSuccessStatusCode();
        var press = Assert.Single(await chat.Bot.UpdatesAsync($"timeout=0&offset={offset}")).GetProperty("callback").GetProperty("message");
        foreach (var message in new[] { sent, await chat.MessageAsync(Id(sent)), await stream.NextMessageAsync("pick"), press })
        {
            Assert.Equal("r", Inline(message).GetProperty("icon").GetString());
            Assert.Equal("""[["r"]]""", message.GetProperty("reply_keyboard_options").GetProperty("icons").GetRawText());
            Assert.Equal(Icons(("r", SvgA)), IconsOf(message));
        }
    }

    [Fact]
    [Trait("Rule", "REL-82")]
    public async Task REL82_the_same_svg_on_many_buttons_is_kept_once()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var sent = await SendAsync(chat, new { inline_keyboard = Row([.. Enumerable.Repeat(Button(SvgA), 30), Button(SvgB)]) });

        Assert.Equal(2, IconsOf(sent).Count);
        Assert.Single(Enumerable.Range(0, 30).Select(i => Inline(sent, i).GetProperty("icon").GetString()).Distinct());
        Assert.Equal((SvgA, SvgB), (Shown(sent, 29), Shown(sent, 30)));
        Assert.Equal(2, (await StoredAsync(chat, Id(sent))).Split("<svg")[1..].Length);
    }

    [Fact]
    [Trait("Rule", "REL-82")]
    public async Task REL82_an_entry_nobody_uses_is_not_kept_and_not_judged()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var icons = Enumerable.Range(0, 300).ToDictionary(i => $"k{i}", i => Svg($"M{i} 0h1"));
        icons["big"] = Svg(new string('1', 65 * 1024));
        icons["empty"] = "";

        var sent = await SendAsync(chat, new { icons, inline_keyboard = Row(Button("k7"), Button("k299")) });

        Assert.Equal(Icons(("k7", icons["k7"]), ("k299", icons["k299"])), IconsOf(sent));
    }

    [Fact]
    [Trait("Rule", "REL-82")]
    [Trait("Rule", "REL-84")]
    public async Task REL82_a_made_key_never_gives_a_picture_to_a_name_without_one()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var sent = await SendAsync(chat, new { icons = Icons(("2", SvgB)), inline_keyboard = Row(Button(SvgA), Button("1"), Button("2")) });

        Assert.Equal((SvgA, (string?)null, SvgB), (Shown(sent), Shown(sent, 1), Shown(sent, 2)));
        Assert.Equal(("3", "1", "2"), (Inline(sent).GetProperty("icon").GetString(), Inline(sent, 1).GetProperty("icon").GetString(),
            Inline(sent, 2).GetProperty("icon").GetString()));
    }

    [Fact]
    [Trait("Rule", "REL-82")]
    public async Task REL82_a_given_key_comes_back_as_it_was_and_one_svg_has_one_key()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var sent = await SendAsync(chat, new
        {
            icons = Icons(("Git Hub", SvgA), ("constructor", SvgB), ("آیکن", SvgC), ("same", SvgA)),
            inline_keyboard = Row(Button(SvgA), Button("Git Hub"), Button("same"), Button("constructor"), Button("آیکن")),
        });

        Assert.Equal(Icons(("Git Hub", SvgA), ("constructor", SvgB), ("آیکن", SvgC)), IconsOf(await chat.MessageAsync(Id(sent))));
        Assert.Equal((SvgA, SvgA, SvgA), (Shown(sent), Shown(sent, 1), Shown(sent, 2)));
    }

    [Theory]
    [Trait("Rule", "REL-82")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"<svg/>\"")]
    [InlineData("""{"r":"<svg/>","s":7}""")]
    [InlineData("""{"r":"<svg/>","s":null}""")]
    public async Task REL82_icons_of_a_wrong_shape_is_400_and_names_the_field(string icons)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var old = Id(await SendAsync(chat, new { text = "old" }));
        var fields = new { icons = Json(icons), inline_keyboard = Row(Button("r")) };

        foreach (var call in new[] { PostAsync(chat, fields), chat.EditAsync(old, fields) })
            Assert.Contains("icons", await RefusedAsync("bad_request", call), StringComparison.Ordinal);

        Assert.Equal(2, (await app.MessagesAsync()).Count);
    }

    [Fact]
    [Trait("Rule", "REL-82")]
    public async Task REL82_what_the_bot_got_can_be_sent_back()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var sent = await SendAsync(chat, new { inline_keyboard = Row(Button(SvgA), Button(SvgB)), reply_keyboard = Row(new { text = "C", icon = SvgC }) });
        var back = new { text = "new", inline_keyboard = sent.GetProperty("inline_keyboard"), icons = sent.GetProperty("icons") };

        var edited = await OkAsync(chat.EditAsync(Id(sent), back));
        var again = await SendAsync(chat, back);

        Assert.Equal((SvgA, SvgB, SvgC), (Shown(edited), Shown(edited, 1), ShownInReply(edited)));
        Assert.Equal(sent.GetProperty("inline_keyboard").GetRawText(), edited.GetProperty("inline_keyboard").GetRawText());
        Assert.Equal((SvgA, SvgB, 2), (Shown(again), Shown(again, 1), IconsOf(again).Count));
    }

    // ---- REL-83: sizes ----

    /// <summary>An SVG of exactly this many bytes in UTF-8, with Persian letters (two bytes each) in its title.</summary>
    private static string SvgOfBytes(int bytes, string mark = "")
    {
        const string End = "</title></svg>";
        var head = $"<svg xmlns=\"http://www.w3.org/2000/svg\"><title>سلام {mark}";
        return head + new string('a', bytes - Encoding.UTF8.GetByteCount(head) - End.Length) + End;
    }

    [Fact]
    [Trait("Rule", "REL-83")]
    public async Task REL83_one_svg_at_the_limit_and_one_byte_over()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var sent = await SendAsync(chat, new { inline_keyboard = Row(Button(SvgOfBytes(64 * 1024))) });
        var over = SvgOfBytes((64 * 1024) + 1);
        object[] wrong =
        [
            new { inline_keyboard = Row(Button(over)) },
            new { reply_keyboard = Row(new { text = "A", icon = over }) },
            new { icons = Icons(("r", over)), inline_keyboard = Row(Button("r")) },
        ];

        Assert.Equal(SvgOfBytes(64 * 1024), Shown(sent));
        foreach (var call in wrong.Select(fields => PostAsync(chat, fields)).Append(chat.EditAsync(Id(sent), wrong[0])))
        {
            var message = await RefusedAsync("icon_too_big", call);
            Assert.Contains("icon", message, StringComparison.Ordinal);
            Assert.Contains("64 KB", message, StringComparison.Ordinal);
        }

        Assert.Equal(2, (await app.MessagesAsync()).Count);
    }

    [Fact]
    [Trait("Rule", "REL-83")]
    public async Task REL83_the_svgs_of_one_call_together()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        static object[] Different(int count, int kb) => [.. Enumerable.Range(0, count).Select(i => Button(SvgOfBytes(kb * 1024, $"{i}")))];

        var message = await RefusedAsync("icons_too_big", PostAsync(chat, new { inline_keyboard = Row(Different(5, 60)) }));
        // Three full icons plus two halves and one extra byte across the two keyboards.
        await RefusedAsync("icons_too_big", PostAsync(chat, new
        {
            inline_keyboard = Row([.. Different(3, 64), Button(SvgOfBytes(32 * 1024))]),
            reply_keyboard = Row(new { text = "A", icon = SvgOfBytes((32 * 1024) + 1) }),
        }));
        // Both keyboards of the call count together.
        await RefusedAsync("icons_too_big", PostAsync(chat, new
        {
            inline_keyboard = Row(Different(4, 64)), reply_keyboard = Row(new { text = "A", icon = SvgA }),
        }));

        Assert.Contains("icons", message, StringComparison.Ordinal);
        Assert.Contains("256 KB", message, StringComparison.Ordinal);
        Assert.Equal(4, IconsOf(await SendAsync(chat, new { inline_keyboard = Row(Different(4, 64)) })).Count);
        Assert.Single(IconsOf(await SendAsync(chat, new { inline_keyboard = Row([.. Enumerable.Repeat(Button(SvgOfBytes(60 * 1024)), 10)]) })));
        Assert.Equal(3, (await app.MessagesAsync()).Count);
    }

    [Fact]
    [Trait("Rule", "REL-82")]
    [Trait("Rule", "REL-83")]
    [Trait("Rule", "LIVE-02")]
    public async Task REL82_a_full_menu_travels_once_in_history_and_in_the_live_message()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        using var stream = await EventStreamReader.OpenAsync(chat.Browser);
        var icons = Enumerable.Range(1, 4).ToDictionary(i => $"k{i}", i => SvgOfBytes(64 * 1024, $"m{i}"));
        var buttons = Enumerable.Range(0, 40).Select(i => Button($"k{(i % 4) + 1}")).ToArray();

        var sent = await SendAsync(chat, new { icons, inline_keyboard = Row(buttons) });

        foreach (var message in new[] { await chat.MessageAsync(Id(sent)), await stream.NextMessageAsync("pick") })
        {
            Assert.Equal(icons, IconsOf(message));
            Assert.Equal(40, message.GetProperty("inline_keyboard")[0].GetArrayLength());
            // Four SVGs, with room for JSON escaping, button fields and message metadata.
            Assert.InRange(Encoding.UTF8.GetByteCount(message.GetRawText()), 256 * 1024, 264 * 1024);
        }
    }

    [Fact]
    [Trait("Rule", "REL-83")]
    public async Task REL83_a_bot_has_no_limit_on_its_number_of_icons()
    {
        await using var app = await RelayApp.StartAsync(postgres, ManyCalls);
        var chat = await Chat.StartAsync(app);

        for (var i = 0; i < 20; i++)
        {
            var buttons = Enumerable.Range(0, 25).Select(j => Svg($"M{i} {j}h1")).ToArray();
            var sent = await SendAsync(chat, new { inline_keyboard = Row([.. buttons.Select(svg => Button(svg))]) });
            Assert.Equal(buttons, Enumerable.Range(0, 25).Select(j => Shown(sent, j)));
        }
    }

    [Fact]
    [Trait("Rule", "REL-83")]
    public async Task REL83_an_admin_lowers_the_limit_and_old_messages_stay()
    {
        await using var app = await RelayApp.StartAsync(postgres, ("Identity:AdminPhones", "09129990001"));
        var chat = await Chat.StartAsync(app);
        var (admin, _) = await app.LoginAsync("Owner", "09129990001");
        var big = SvgOfBytes(30 * 1024);
        var fields = new { reply_keyboard = Row(new { text = "A", icon = big }), inline_keyboard = Row(Button(SvgA)) };
        var id = Id(await SendAsync(chat, fields));

        (await admin.PutAsJsonAsync("/api/admin/settings/Relay:MaxIconSvgKb", new { value = "20" }, Cancel)).EnsureSuccessStatusCode();

        Assert.Equal(big, ShownInReply(await chat.MessageAsync(id)));
        Assert.Contains("20 KB", await RefusedAsync("icon_too_big", PostAsync(chat, fields)), StringComparison.Ordinal);
        // The stored SVG of the reply keyboard is not what this call sends.
        Assert.Equal(big, ShownInReply(await OkAsync(chat.EditAsync(id, new { text = "new" }))));
    }

    // ---- REL-84: a key with no drawing ----

    [Fact]
    [Trait("Rule", "REL-84")]
    public async Task REL84_a_name_of_the_old_way_is_kept_and_its_button_works()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var offset = (await chat.Bot.UpdatesAsync())[^1].Id() + 1;

        var sent = await SendAsync(chat, new { inline_keyboard = Row(Button("github")) });

        Assert.Equal("github", Inline(sent).GetProperty("icon").GetString());
        Assert.False(sent.TryGetProperty("icons", out _));
        (await chat.PressAsync(Id(sent), "a")).EnsureSuccessStatusCode();
        Assert.Equal("a", Assert.Single(await chat.Bot.UpdatesAsync($"timeout=0&offset={offset}")).GetProperty("callback").GetProperty("data").GetString());
    }

    [Theory]
    [Trait("Rule", "REL-84")]
    [InlineData("icons/refresh.svg")]
    [InlineData("Git Hub")]
    [InlineData("a234567890123456789012345678901234567890123456789012345678901234")]
    public async Task REL84_any_text_of_at_most_64_characters_is_a_key(string key)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var sent = await SendAsync(chat, new { inline_keyboard = Row(Button(key)), reply_keyboard = Row(new { text = "A", icon = key }) });

        Assert.Equal(key, Inline(sent).GetProperty("icon").GetString());
        Assert.False(sent.TryGetProperty("icons", out _));
    }

    [Fact]
    [Trait("Rule", "REL-84")]
    public async Task REL84_an_address_in_place_of_the_svg_says_what_to_send()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var message = await RefusedAsync("bad_keyboard",
            PostAsync(chat, new { inline_keyboard = Row(Button("data:image/svg+xml;base64," + new string('A', 374))) }));

        Assert.Contains("text of the SVG", message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "REL-84")]
    public async Task REL84_an_icon_of_an_older_message_is_not_looked_up()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        await SendAsync(chat, new { icons = Icons(("r", SvgA)), inline_keyboard = Row(Button("r")) });

        var sent = await SendAsync(chat, new { inline_keyboard = Row(Button("r")) });

        Assert.Equal("r", Inline(sent).GetProperty("icon").GetString());
        Assert.False(sent.TryGetProperty("icons", out _));
    }

    // ---- REL-85: icons follow their buttons ----

    [Fact]
    [Trait("Rule", "REL-85")]
    public async Task REL85_an_edit_takes_the_svgs_of_its_own_call()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var fields = new { icons = Icons(("r", SvgA)), inline_keyboard = Row(Button("r")) };
        var id = Id(await SendAsync(chat, fields));

        Assert.Equal(SvgA, Shown(await OkAsync(chat.EditAsync(id, new { text = "one", fields.icons, fields.inline_keyboard }))));
        var bare = await OkAsync(chat.EditAsync(id, new { text = "two" }));
        var back = await OkAsync(chat.EditAsync(id, new { inline_keyboard = Row(Button(SvgB)) }));

        Assert.False(bare.TryGetProperty("icons", out _) || bare.TryGetProperty("inline_keyboard", out _));
        Assert.Equal(("two", SvgB, 1), (back.GetProperty("text").GetString(), Shown(back), IconsOf(back).Count));
    }

    [Fact]
    [Trait("Rule", "REL-85")]
    public async Task REL85_one_key_for_two_svgs_in_the_two_keyboards()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var id = Id(await SendAsync(chat, new { icons = Icons(("r", SvgA)), reply_keyboard = Row(new { text = "A", icon = "r" }) }));

        var both = await OkAsync(chat.EditAsync(id, new { icons = Icons(("r", SvgB)), inline_keyboard = Row(Button("r")) }));
        // A name with no SVG in the call gets no picture, also when the reply keyboard has one under that key.
        var name = await OkAsync(chat.EditAsync(id, new { inline_keyboard = Row(Button("r")) }));

        Assert.Equal((SvgA, SvgB), (ShownInReply(both), Shown(both)));
        Assert.Equal((SvgA, (string?)null), (ShownInReply(name), Shown(name)));
        Assert.Equal("r", Inline(name).GetProperty("icon").GetString());
    }

    [Fact]
    [Trait("Rule", "REL-85")]
    public async Task REL85_the_drawing_and_not_the_key_is_what_changes()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var id = Id(await SendAsync(chat, new { icons = Icons(("r", SvgA)), inline_keyboard = Row(Button("r")) }));

        await RefusedAsync("not_modified", chat.EditAsync(id, new { icons = Icons(("other", SvgA)), inline_keyboard = Row(Button("other")) }));
        await RefusedAsync("not_modified", chat.EditAsync(id, new { text = "pick", inline_keyboard = Row(Button(SvgA)) }));

        Assert.Equal(SvgB, Shown(await OkAsync(chat.EditAsync(id, new { icons = Icons(("r", SvgB)), inline_keyboard = Row(Button("r")) }))));
    }

    // ---- REL-88: the owner's final acceptance, the server's half ----

    [Fact]
    [Trait("Rule", "REL-88")]
    public async Task REL88_a_new_bot_puts_a_downloaded_lucide_file_on_a_button_with_one_call()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var svg = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Lucide", "refresh-cw.svg"), Cancel);

        var sent = await SendAsync(chat, new { text = "Menu", inline_keyboard = Row(Button(svg, "r", "Refresh")) });

        Assert.Equal(svg.Trim(), Shown(await chat.MessageAsync(Id(sent))));
    }
}
