using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Relay.Contracts;
using Dalan.Relay.Data;
using Dalan.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dalan.Relay.Tests;

/// <summary>Replies, formatting, switch buttons, caption edits, the press wait and one bot's manifest and icon (REL-18, REL-20, REL-23, REL-52 to REL-54, REL-68).</summary>
public class ReplyAndFormatTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Cancel)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private static Task<HttpResponseMessage> BotSendsAsync(Chat chat, object body) => chat.Bot.PostAsJsonAsync("/v1/messages", body, Cancel);

    [Fact]
    [Trait("Rule", "REL-18")]
    public async Task REL18_settings_have_the_press_wait()
    {
        await using var app = await RelayApp.StartAsync(postgres, ("Relay:ClientPressWaitSeconds", "9"));
        var (browser, _) = await app.LoginAsync();

        Assert.Equal(9, (await browser.JsonAsync("/api/settings")).GetProperty("press_wait_seconds").GetInt32());
    }

    [Fact]
    [Trait("Rule", "REL-52")]
    public async Task REL52_user_replies_to_the_bot_and_the_bot_gets_a_copy()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        await chat.Bot.UpdatesAsync();
        var question = await chat.BotSaysAsync("Which session?");

        var sent = await BodyAsync(await chat.Browser.PostAsJsonAsync(
            $"/api/bots/{chat.BotId}/messages", new { text = "the second", reply_to = question }, Cancel));

        var reply = sent.GetProperty("reply_to");
        Assert.Equal(question, reply.GetProperty("id").GetInt64());
        Assert.Equal("bot", reply.GetProperty("from").GetString());
        Assert.Equal("Which session?", reply.GetProperty("text").GetString());
        var update = (await chat.Bot.UpdatesAsync())[^1].GetProperty("message");
        Assert.Equal("Which session?", update.GetProperty("reply_to").GetProperty("text").GetString());
        Assert.Equal(question, (await chat.MessageAsync(sent.GetProperty("id").GetInt64())).GetProperty("reply_to").GetProperty("id").GetInt64());
    }

    [Fact]
    [Trait("Rule", "REL-52")]
    public async Task REL52_a_file_replies_with_the_header()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var question = await chat.BotSaysAsync("Send a picture");

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bots/{chat.BotId}/files") { Content = new ByteArrayContent(Png) };
        request.Content.Headers.ContentType = new("image/png");
        request.Headers.Add("X-File-Name", "a.png");
        request.Headers.Add("X-Reply-To", question.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var sent = await BodyAsync(await chat.Browser.SendAsync(request, Cancel));

        Assert.Equal(question, sent.GetProperty("reply_to").GetProperty("id").GetInt64());
    }

    [Fact]
    [Trait("Rule", "REL-52")]
    public async Task REL52_bot_replies_to_the_user_and_the_copy_stays_after_an_edit()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var said = await BodyAsync(await chat.Browser.SayAsync(chat.BotId, "hello"));
        var userMessage = said.GetProperty("id").GetInt64();

        var sent = await BodyAsync(await BotSendsAsync(chat, new { user_id = chat.UserId, text = "hi", reply_to = userMessage }));

        Assert.Equal("user", sent.GetProperty("reply_to").GetProperty("from").GetString());
        await BodyAsync(await chat.EditAsync(sent.GetProperty("id").GetInt64(), new { text = "hi again" }));
        var shown = await chat.MessageAsync(sent.GetProperty("id").GetInt64());
        Assert.Equal("hi again", shown.GetProperty("text").GetString());
        Assert.Equal(userMessage, shown.GetProperty("reply_to").GetProperty("id").GetInt64());
        Assert.Equal("hello", shown.GetProperty("reply_to").GetProperty("text").GetString());
    }

    [Fact]
    [Trait("Rule", "REL-52")]
    public async Task REL52_reply_to_a_missing_or_deleted_message_is_404()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var gone = await chat.BotSaysAsync("old");
        await chat.DeleteAsync(gone);
        var before = (await app.MessagesAsync()).Count;

        var user = await chat.Browser.PostAsJsonAsync($"/api/bots/{chat.BotId}/messages", new { text = "x", reply_to = gone }, Cancel);
        var bot = await BotSendsAsync(chat, new { user_id = chat.UserId, text = "x", reply_to = 99 });

        Assert.Equal(HttpStatusCode.NotFound, user.StatusCode);
        Assert.Equal("message_not_found", await user.ErrorCodeAsync());
        Assert.Equal(HttpStatusCode.NotFound, bot.StatusCode);
        Assert.Equal("message_not_found", await bot.ErrorCodeAsync());
        Assert.Equal(before, (await app.MessagesAsync()).Count);
    }

    [Fact]
    [Trait("Rule", "REL-53")]
    public async Task REL53_entities_are_stored_and_given_to_everyone()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var entities = Json("""[{"type":"bold","offset":3,"length":3},{"type":"text_link","offset":0,"length":2,"url":"https://dalanet.ir"}]""");

        var sent = await BodyAsync(await BotSendsAsync(chat, new { user_id = chat.UserId, text = "hi Ali", entities }));

        Assert.Equal(2, sent.GetProperty("entities").GetArrayLength());
        var shown = (await chat.MessageAsync(sent.GetProperty("id").GetInt64())).GetProperty("entities");
        Assert.Equal("text_link", shown[0].GetProperty("type").GetString());
        Assert.Equal("https://dalanet.ir", shown[0].GetProperty("url").GetString());
        Assert.Equal(("bold", 3, 3), (shown[1].GetProperty("type").GetString(), shown[1].GetProperty("offset").GetInt32(), shown[1].GetProperty("length").GetInt32()));
    }

    [Theory]
    [Trait("Rule", "REL-53")]
    [InlineData("""[{"type":"bold","offset":4,"length":3}]""")]
    [InlineData("""[{"type":"blink","offset":0,"length":1}]""")]
    [InlineData("""[{"type":"text_link","offset":0,"length":1}]""")]
    [InlineData("""[{"type":"text_link","offset":0,"length":1,"url":"javascript:alert(1)"}]""")]
    [InlineData("""[{"type":"bold","offset":0,"length":3},{"type":"italic","offset":2,"length":3}]""")]
    [InlineData("""[{"type":"bold","offset":0,"length":0}]""")]
    public async Task REL53_broken_entities_are_400_and_nothing_is_stored(string entities)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var before = (await app.MessagesAsync()).Count;

        var response = await BotSendsAsync(chat, new { user_id = chat.UserId, text = "hi Ali", entities = Json(entities) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_entities", await response.ErrorCodeAsync());
        Assert.Equal(before, (await app.MessagesAsync()).Count);
    }

    [Fact]
    [Trait("Rule", "REL-53")]
    public async Task REL53_nested_entities_are_fine_and_too_many_are_not()
    {
        await using var app = await RelayApp.StartAsync(postgres, ("Relay:MaxTextEntities", "2"));
        var chat = await Chat.StartAsync(app);

        var nested = await BotSendsAsync(chat, new
        {
            user_id = chat.UserId, text = "abc", entities = Json("""[{"type":"bold","offset":0,"length":3},{"type":"italic","offset":1,"length":1}]"""),
        });
        var tooMany = await BotSendsAsync(chat, new
        {
            user_id = chat.UserId, text = "abc",
            entities = Json("""[{"type":"bold","offset":0,"length":1},{"type":"bold","offset":1,"length":1},{"type":"bold","offset":2,"length":1}]"""),
        });

        Assert.Equal(HttpStatusCode.OK, nested.StatusCode);
        Assert.Equal("bad_entities", await tooMany.ErrorCodeAsync());
    }

    private const string TwoByTwo = """
        [{"type":"table","offset":0,"length":11,"table":{"align":[null,"right"],"rows":[
          [{"text":"a"},{"text":"b"}],
          [{"text":"1","entities":[{"type":"bold","offset":0,"length":1}]},{"text":"2"}]]}}]
        """;

    [Fact]
    [Trait("Rule", "REL-68")]
    public async Task REL68_a_table_is_kept_with_its_cells_and_alignment()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var sent = await BodyAsync(await BotSendsAsync(chat, new { user_id = chat.UserId, text = "a | b\n1 | 2", entities = Json(TwoByTwo) }));

        var table = (await chat.MessageAsync(sent.GetProperty("id").GetInt64())).GetProperty("entities")[0];
        Assert.Equal("table", table.GetProperty("type").GetString());
        var rows = table.GetProperty("table").GetProperty("rows");
        Assert.Equal("b", rows[0][1].GetProperty("text").GetString());
        Assert.Equal("bold", rows[1][0].GetProperty("entities")[0].GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, table.GetProperty("table").GetProperty("align")[0].ValueKind);
        Assert.Equal("right", table.GetProperty("table").GetProperty("align")[1].GetString());
    }

    [Theory]
    [Trait("Rule", "REL-68")]
    // Rows of different length.
    [InlineData("""[{"type":"table","offset":0,"length":5,"table":{"rows":[[{"text":"a"},{"text":"b"}],[{"text":"1"},{"text":"2"},{"text":"3"}]]}}]""")]
    // No rows, and no table at all.
    [InlineData("""[{"type":"table","offset":0,"length":5,"table":{"rows":[]}}]""")]
    [InlineData("""[{"type":"table","offset":0,"length":5}]""")]
    // A table inside bold, and a pre inside a cell.
    [InlineData("""[{"type":"bold","offset":0,"length":9},{"type":"table","offset":0,"length":5,"table":{"rows":[[{"text":"a"}]]}}]""")]
    [InlineData("""[{"type":"table","offset":0,"length":5,"table":{"rows":[[{"text":"a","entities":[{"type":"pre","offset":0,"length":1}]}]]}}]""")]
    // An unknown alignment and a cell entity past its text.
    [InlineData("""[{"type":"table","offset":0,"length":5,"table":{"align":["middle"],"rows":[[{"text":"a"}]]}}]""")]
    [InlineData("""[{"type":"table","offset":0,"length":5,"table":{"rows":[[{"text":"a","entities":[{"type":"bold","offset":0,"length":2}]}]]}}]""")]
    public async Task REL68_a_broken_table_is_400_and_nothing_is_stored(string entities)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var before = (await app.MessagesAsync()).Count;

        var response = await BotSendsAsync(chat, new { user_id = chat.UserId, text = "a | b\n1 | 2", entities = Json(entities) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_entities", await response.ErrorCodeAsync());
        Assert.Equal(before, (await app.MessagesAsync()).Count);
    }

    [Fact]
    [Trait("Rule", "REL-68")]
    public async Task REL68_table_limits_are_settings_and_cell_entities_count()
    {
        await using var app = await RelayApp.StartAsync(postgres,
            ("Relay:MaxTableColumns", "1"), ("Relay:MaxTableRows", "1"), ("Relay:MaxTextEntities", "1"));
        var chat = await Chat.StartAsync(app);

        var wide = await BotSendsAsync(chat, new
        {
            user_id = chat.UserId, text = "a | b", entities = Json("""[{"type":"table","offset":0,"length":5,"table":{"rows":[[{"text":"a"},{"text":"b"}]]}}]"""),
        });
        var tall = await BotSendsAsync(chat, new
        {
            user_id = chat.UserId, text = "a\nb", entities = Json("""[{"type":"table","offset":0,"length":3,"table":{"rows":[[{"text":"a"}],[{"text":"b"}]]}}]"""),
        });
        var counted = await BotSendsAsync(chat, new
        {
            user_id = chat.UserId, text = "a",
            entities = Json("""[{"type":"table","offset":0,"length":1,"table":{"rows":[[{"text":"a","entities":[{"type":"bold","offset":0,"length":1}]}]]}}]"""),
        });
        var fits = await BotSendsAsync(chat, new
        {
            user_id = chat.UserId, text = "a", entities = Json("""[{"type":"table","offset":0,"length":1,"table":{"rows":[[{"text":"a"}]]}}]"""),
        });

        Assert.Equal("bad_entities", await wide.ErrorCodeAsync());
        Assert.Equal("bad_entities", await tall.ErrorCodeAsync());
        Assert.Equal("bad_entities", await counted.ErrorCodeAsync());
        Assert.Equal(HttpStatusCode.OK, fits.StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-23")]
    [Trait("Rule", "REL-53")]
    public async Task REL23_text_edit_replaces_entities_and_a_button_edit_keeps_them()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);
        var sent = await BodyAsync(await BotSendsAsync(chat, new
        {
            user_id = chat.UserId, text = "wait", entities = Json("""[{"type":"italic","offset":0,"length":4}]"""),
        }));
        var id = sent.GetProperty("id").GetInt64();

        await BodyAsync(await chat.EditAsync(id, new { inline_keyboard = new[] { new[] { new { text = "B", callback_data = "b" } } } }));
        Assert.Equal("italic", (await chat.MessageAsync(id)).GetProperty("entities")[0].GetProperty("type").GetString());

        await BodyAsync(await chat.EditAsync(id, new { text = "done", entities = Json("""[{"type":"bold","offset":0,"length":4}]""") }));
        Assert.Equal("bold", (await chat.MessageAsync(id)).GetProperty("entities")[0].GetProperty("type").GetString());

        await BodyAsync(await chat.EditAsync(id, new { text = "done" }));
        Assert.False((await chat.MessageAsync(id)).TryGetProperty("entities", out _));
    }

    [Fact]
    [Trait("Rule", "REL-20")]
    public async Task REL20_switch_query_button_is_stored()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var id = await chat.BotSaysAsync("todo", new[] { new[] { new { text = "Edit", switch_query = "todo 7 " } } });

        var button = (await chat.MessageAsync(id)).GetProperty("inline_keyboard")[0][0];
        Assert.Equal("todo 7 ", button.GetProperty("switch_query").GetString());
        Assert.False(button.TryGetProperty("callback_data", out _));
    }

    [Fact]
    [Trait("Rule", "REL-20")]
    public async Task REL20_a_button_with_two_kinds_is_bad()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        var response = await BotSendsAsync(chat, new
        {
            user_id = chat.UserId, text = "x", inline_keyboard = new[] { new[] { new { text = "A", callback_data = "a", switch_query = "" } } },
        });

        Assert.Equal("bad_keyboard", await response.ErrorCodeAsync());
    }

    /// <summary>A picture that is only its header: enough for the size to be read.</summary>
    private static byte[] PngOf(int width, int height) =>
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R',
        (byte)(width >> 24), (byte)(width >> 16), (byte)(width >> 8), (byte)width,
        (byte)(height >> 24), (byte)(height >> 16), (byte)(height >> 8), (byte)height, 8, 6, 0, 0, 0,
    ];

    private static byte[] JpegOf(int width, int height) =>
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 0, 0, 0xFF, 0xC0, 0, 11, 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 1, 1, 0x11, 0];

    private static byte[] WebpOf(int width, int height)
    {
        // VP8X: the canvas size minus one, in three bytes each.
        byte[] head = [.. "RIFF"u8, 22, 0, 0, 0, .. "WEBPVP8X"u8, 10, 0, 0, 0, 0, 0, 0, 0];
        return [.. head, (byte)(width - 1), (byte)((width - 1) >> 8), (byte)((width - 1) >> 16), (byte)(height - 1), (byte)((height - 1) >> 8), (byte)((height - 1) >> 16)];
    }

    private static async Task<JsonElement> ManifestWithIconAsync(DalanApp app, byte[]? icon)
    {
        var (botId, _) = await app.AddBotAsync("mofidbot");
        if (icon is not null)
            Assert.Equal(BotError.None, await app.Services.GetRequiredService<IBotGateway>().SetIconAsync(botId, new MemoryStream(icon), Cancel));
        return await BodyAsync(await app.CreateClient().GetAsync("/@MofidBot/manifest.webmanifest", Cancel));
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_manifest_of_a_bot_installs_its_chat_with_only_its_icon()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, _) = await app.AddBotAsync("mofidbot");
        Assert.Equal(BotError.None, await app.Services.GetRequiredService<IBotGateway>().SetIconAsync(botId, new MemoryStream(PngOf(512, 512)), Cancel));

        var response = await app.CreateClient().GetAsync("/@MofidBot/manifest.webmanifest", Cancel);

        var manifest = await BodyAsync(response);
        Assert.Equal("application/manifest+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("/@mofidbot", manifest.GetProperty("start_url").GetString());
        Assert.Equal("/@mofidbot", manifest.GetProperty("scope").GetString());
        Assert.Equal("/@mofidbot", manifest.GetProperty("id").GetString());
        Assert.Equal("Test bot", manifest.GetProperty("name").GetString());
        Assert.Equal("standalone", manifest.GetProperty("display").GetString());
        var icons = manifest.GetProperty("icons");
        Assert.Equal(2, icons.GetArrayLength());
        Assert.StartsWith($"/api/bots/{botId}/icon?v=", icons[0].GetProperty("src").GetString(), StringComparison.Ordinal);
        Assert.Equal("image/png", icons[0].GetProperty("type").GetString());
        Assert.Equal("512x512", icons[0].GetProperty("sizes").GetString());
        Assert.Equal("any", icons[0].GetProperty("purpose").GetString());
        Assert.StartsWith($"/api/bots/{botId}/icon-maskable.svg?v=", icons[1].GetProperty("src").GetString(), StringComparison.Ordinal);
        Assert.Equal("512x512", icons[1].GetProperty("sizes").GetString());
        Assert.Equal("maskable", icons[1].GetProperty("purpose").GetString());
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_the_maskable_icon_holds_the_picture_as_it_is_inside_the_safe_zone()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var png = PngOf(512, 512);
        var icons = (await ManifestWithIconAsync(app, png)).GetProperty("icons");
        var src = icons[1].GetProperty("src").GetString()!;
        Assert.Equal("image/svg+xml", icons[1].GetProperty("type").GetString());

        var response = await app.CreateClient().GetAsync(src, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/svg+xml", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        var svg = await response.Content.ReadAsStringAsync(Cancel);
        Assert.Contains("""<rect width="512" height="512" fill="#f4f6f5"/>""", svg, StringComparison.Ordinal);
        // The PNG's bytes as they are, so its transparency stays; 80% of the side, in the middle.
        Assert.Contains("""<image x="51" y="51" width="410" height="410" href="data:image/png;base64,""" + Convert.ToBase64String(png) + "\"", svg, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_no_maskable_icon_for_an_icon_not_fit_for_an_app()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, _) = await app.AddBotAsync("mofidbot");
        Assert.Equal(BotError.None, await app.Services.GetRequiredService<IBotGateway>().SetIconAsync(botId, new MemoryStream(PngOf(100, 100)), Cancel));

        var response = await app.CreateClient().GetAsync($"/api/bots/{botId}/icon-maskable.svg", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_a_jpeg_icon_goes_into_the_manifest_as_an_svg_that_holds_it()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var jpeg = JpegOf(512, 512);
        var icon = (await ManifestWithIconAsync(app, jpeg)).GetProperty("icons");

        Assert.Equal(2, icon.GetArrayLength());
        Assert.Equal("maskable", icon[1].GetProperty("purpose").GetString());
        var src = icon[0].GetProperty("src").GetString()!;
        Assert.Matches(@"^/api/bots/\d+/icon\.svg\?v=\d+$", src);
        Assert.Equal("image/svg+xml", icon[0].GetProperty("type").GetString());
        Assert.Equal("512x512", icon[0].GetProperty("sizes").GetString());
        Assert.Equal("any", icon[0].GetProperty("purpose").GetString());

        var response = await app.CreateClient().GetAsync(src, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/svg+xml", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        var svg = await response.Content.ReadAsStringAsync(Cancel);
        Assert.Contains("""width="512" height="512" """, svg, StringComparison.Ordinal);
        Assert.Contains("data:image/jpeg;base64," + Convert.ToBase64String(jpeg), svg, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_a_png_icon_has_no_svg()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, _) = await app.AddBotAsync("mofidbot");
        Assert.Equal(BotError.None, await app.Services.GetRequiredService<IBotGateway>().SetIconAsync(botId, new MemoryStream(PngOf(512, 512)), Cancel));

        var response = await app.CreateClient().GetAsync($"/api/bots/{botId}/icon.svg", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_size_is_read_from_png_jpeg_and_webp_headers()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, _) = await app.AddBotAsync("mofidbot");
        var gateway = app.Services.GetRequiredService<IBotGateway>();
        var browser = app.CreateClient();

        foreach (var (icon, sizes) in new[] { (PngOf(300, 300), "300x300"), (JpegOf(640, 640), "640x640"), (WebpOf(256, 256), "256x256") })
        {
            Assert.Equal(BotError.None, await gateway.SetIconAsync(botId, new MemoryStream(icon), Cancel));
            var manifest = await BodyAsync(await browser.GetAsync("/@mofidbot/manifest.webmanifest", Cancel));
            Assert.Equal(sizes, manifest.GetProperty("icons")[0].GetProperty("sizes").GetString());
        }
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_an_icon_saved_before_the_size_was_kept_is_read_when_asked()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, _) = await app.AddBotAsync("mofidbot");
        Assert.Equal(BotError.None, await app.Services.GetRequiredService<IBotGateway>().SetIconAsync(botId, new MemoryStream(PngOf(400, 400)), Cancel));
        await using (var db = await app.Services.GetRequiredService<IDbContextFactory<RelayDb>>().CreateDbContextAsync(Cancel))
            await db.Bots.ExecuteUpdateAsync(set => set.SetProperty(b => b.IconWidth, (int?)null).SetProperty(b => b.IconHeight, (int?)null), Cancel);

        var manifest = await BodyAsync(await app.CreateClient().GetAsync("/@mofidbot/manifest.webmanifest", Cancel));

        Assert.Equal("400x400", manifest.GetProperty("icons")[0].GetProperty("sizes").GetString());
    }

    [Theory]
    [Trait("Rule", "REL-54")]
    [InlineData(null)]
    [InlineData(100)]
    [InlineData(600)]
    public async Task REL54_an_icon_not_fit_for_an_app_gives_dalans_icons(int? side)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        // None, a 100 by 100 one, and a 600 by 400 one.
        var icon = side switch { null => null, 100 => PngOf(100, 100), _ => PngOf(600, 400) };

        var manifest = await ManifestWithIconAsync(app, icon);
        var address = await app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }).GetAsync("/@mofidbot/icon", Cancel);

        Assert.Equal(["/icons/icon-192.png", "/icons/icon-512.png"], manifest.GetProperty("icons").EnumerateArray().Select(i => i.GetProperty("src").GetString()).ToArray());
        Assert.Equal("/icons/icon-192.png", address.Headers.Location?.OriginalString);
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_icon_address_gives_the_bots_icon()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, _) = await app.AddBotAsync("mofidbot");
        var png = PngOf(512, 512);
        Assert.Equal(BotError.None, await app.Services.GetRequiredService<IBotGateway>().SetIconAsync(botId, new MemoryStream(png), Cancel));

        var response = await app.CreateClient().GetAsync("/@MofidBot/icon", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await response.Content.ReadAsByteArrayAsync(Cancel));
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_bot_page_links_its_manifest_and_icon_and_other_pages_the_main_ones()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var client = app.CreateClient();

        var botPage = await client.GetStringAsync("/@mofidbot", Cancel);
        var chats = await client.GetStringAsync("/chats", Cancel);

        Assert.Contains("""<link rel="manifest" href="/@mofidbot/manifest.webmanifest">""", botPage, StringComparison.Ordinal);
        Assert.Contains("""<link rel="icon" href="/@mofidbot/icon">""", botPage, StringComparison.Ordinal);
        Assert.Contains("""<link rel="apple-touch-icon" href="/@mofidbot/icon">""", botPage, StringComparison.Ordinal);
        Assert.Contains("""<link rel="manifest" href="/manifest.webmanifest">""", chats, StringComparison.Ordinal);
        Assert.Contains("""<link rel="icon" href="/icons/icon.svg" type="image/svg+xml">""", chats, StringComparison.Ordinal);
        Assert.Contains("""<link rel="apple-touch-icon" href="/icons/icon-192.png">""", chats, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "REL-54")]
    public async Task REL54_no_manifest_for_an_unknown_or_suspended_bot()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var (botId, _) = await app.AddBotAsync("mofidbot");
        await using (var db = await app.Services.GetRequiredService<IDbContextFactory<RelayDb>>().CreateDbContextAsync(Cancel))
            await db.Bots.Where(b => b.Id == botId).ExecuteUpdateAsync(set => set.SetProperty(b => b.SuspendedAt, DateTimeOffset.UtcNow), Cancel);
        var client = app.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/@nobot/manifest.webmanifest", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/@mofidbot/manifest.webmanifest", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/@nobot/icon", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/@mofidbot/icon", Cancel)).StatusCode);
    }
}
