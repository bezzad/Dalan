using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>The size of a page of messages (REL-86) and how it travels (REL-87).</summary>
public class MessagePageTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>A chat with its "/start" (message 1) and then bot messages, each with one icon of its own of this many KB.</summary>
    private static async Task<Chat> ChatOfAsync(DalanApp app, params int[] kilobytes)
    {
        var chat = await Chat.StartAsync(app);
        await PostgresServer.ExecuteAsync(app.ConnectionString, $$"""
            INSERT INTO relay.messages (bot_id, user_id, seq, version, direction, content, created_at, pinned, deleted)
            SELECT {{chat.BotId}}, {{chat.UserId}}, n + 1, n + 1, 1, jsonb_build_object('Text', 'm' || n, 'File', null, 'ReplyTo', null,
                'Entities', '[]'::jsonb, 'ReplyKeyboard', null, 'InlineKeyboard', null,
                'Icons', jsonb_build_array(jsonb_build_object('Key', '1', 'Svg', '<svg>' || n || repeat('a', kb * 1024) || '</svg>'))),
                now(), false, false
            FROM unnest(ARRAY[{{string.Join(',', kilobytes)}}]) WITH ORDINALITY AS given (kb, n);
            UPDATE relay.memberships SET last_seq = {{kilobytes.Length + 1}}, last_version = {{kilobytes.Length + 1}}
            WHERE bot_id = {{chat.BotId}} AND user_id = {{chat.UserId}};
            """);
        return chat;
    }

    private static JsonElement[] Messages(JsonElement page) => [.. page.GetProperty("messages").EnumerateArray()];

    private static bool More(JsonElement page) => page.TryGetProperty("more", out var more) && more.GetBoolean();

    private static async Task<JsonElement> SmallPageAsync(Chat chat, string query, int limitKb)
    {
        var page = await chat.PageAsync(query);
        var size = page.GetRawText().Length;
        // The JSON around the contents is small: some fields for each message.
        Assert.True(size <= (limitKb * 1024) + (Messages(page).Length * 400) + 400, $"?{query}: a page of {size} bytes");
        return page;
    }

    [Fact]
    [Trait("Rule", "REL-86")]
    public async Task REL86_older_pages_hold_every_message_once_and_none_is_over_the_size()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await ChatOfAsync(app, [.. Enumerable.Repeat(100, 100)]);

        var ids = new List<long>();
        var page = await SmallPageAsync(chat, "", 2048);
        ids.AddRange(Messages(page).Ids());
        while (More(page))
        {
            page = await SmallPageAsync(chat, $"before={ids[0]}", 2048);
            ids.InsertRange(0, Messages(page).Ids());
        }

        Assert.Equal(Enumerable.Range(1, 101).Select(i => (long)i), ids);
    }

    [Fact]
    [Trait("Rule", "REL-86")]
    public async Task REL86_a_sync_misses_no_change()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await ChatOfAsync(app, [.. Enumerable.Repeat(100, 100)]);

        var versions = new List<long> { 10 };
        JsonElement page;
        do
        {
            page = await SmallPageAsync(chat, $"after={versions[^1]}", 2048);
            versions.AddRange(Messages(page).Select(m => m.GetProperty("version").GetInt64()));
        }
        while (More(page));

        Assert.Equal(Enumerable.Range(10, 92).Select(i => (long)i), versions);
    }

    [Fact]
    [Trait("Rule", "REL-86")]
    public async Task REL86_a_message_over_the_limit_is_a_page_of_its_own()
    {
        await using var app = await RelayApp.StartAsync(postgres, ("Relay:MaxSyncPageKb", "256"));
        var chat = await ChatOfAsync(app, 1, 300, 1, 1);
        // The pinned message does not count.
        await PostgresServer.ExecuteAsync(app.ConnectionString, "UPDATE relay.messages SET pinned = seq = 3");

        var pages = new[] { await chat.PageAsync(), await chat.PageAsync("before=4"), await chat.PageAsync("before=3") };
        var sync = new[] { await chat.PageAsync("after=1"), await chat.PageAsync("after=2"), await chat.PageAsync("after=3") };

        Assert.Equal(["4,5 more", "3 more", "1,2"], pages.Select(Told));
        Assert.Equal(["2 more", "3 more", "4,5"], sync.Select(Told));
        static string Told(JsonElement page) => string.Join(',', Messages(page).Ids()) + (More(page) ? " more" : "");
    }

    [Fact]
    [Trait("Rule", "REL-86")]
    public async Task REL86_a_page_that_is_not_cut_has_no_more()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await ChatOfAsync(app, 1, 1, 1);

        foreach (var query in new[] { "", "limit=2", "after=1", "before=3", "after=9" })
            Assert.False((await chat.PageAsync(query)).TryGetProperty("more", out _), query);
        Assert.Equal(2, Messages(await chat.PageAsync("limit=2")).Length);
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string? encodings)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (encodings is not null) request.Headers.Add("Accept-Encoding", encodings);
        return client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, Cancel);
    }

    [Theory]
    [Trait("Rule", "REL-87")]
    [InlineData("gzip, br", "br")]
    [InlineData("gzip", "gzip")]
    [InlineData("identity", null)]
    [InlineData(null, null)]
    public async Task REL87_the_same_menu_in_each_message_travels_small(string? accepted, string? used)
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await ChatOfAsync(app, [.. Enumerable.Repeat(0, 99)]);
        var icons = JsonSerializer.Serialize(Enumerable.Range(1, 12).Select(i => new
        {
            Key = $"k{i}",
            Svg = $"<svg viewBox=\"0 0 24 24\"><path d=\"{string.Join(' ', Enumerable.Range(1, 90).Select(j => $"M{i * j * 7919 % 9973} {i * j * 104729 % 9967}"))}\"/></svg>",
        }));
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE relay.messages SET content = jsonb_set(content, '{{Icons}}', '{icons}'::jsonb) WHERE direction = 1");
        var path = $"/api/bots/{chat.BotId}/messages";
        var plain = (await chat.PageAsync()).GetRawText();
        Assert.Equal(99 * 12, plain.Split("<svg").Length - 1);

        var response = await GetAsync(chat.Browser, path, accepted);
        var body = await response.Content.ReadAsByteArrayAsync(Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        Assert.Equal(used, response.Content.Headers.ContentEncoding.SingleOrDefault());
        Assert.Contains("Accept-Encoding", response.Headers.Vary);
        if (used is not null) Assert.True(body.Length * 10 < plain.Length, $"{body.Length} of {plain.Length} bytes");
        using Stream read = used switch
        {
            "br" => new BrotliStream(new MemoryStream(body), CompressionMode.Decompress),
            "gzip" => new GZipStream(new MemoryStream(body), CompressionMode.Decompress),
            _ => new MemoryStream(body),
        };
        Assert.Equal(plain, await new StreamReader(read).ReadToEndAsync(Cancel));
    }

    [Fact]
    [Trait("Rule", "REL-87")]
    [Trait("Rule", "LIVE-01")]
    public async Task REL87_the_stream_and_the_bot_api_are_sent_as_before()
    {
        await using var app = await RelayApp.StartAsync(postgres);
        var chat = await Chat.StartAsync(app);

        using var stream = await GetAsync(chat.Browser, "/api/events", "gzip, br");
        var updates = await GetAsync(chat.Bot, "/v1/updates?timeout=0", "gzip, br");
        var commands = await GetAsync(chat.Browser, $"/api/bots/{chat.BotId}/commands", "gzip, br");

        foreach (var response in new[] { stream, updates, commands })
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Empty(response.Content.Headers.ContentEncoding);
        }

        using var lines = new StreamReader(await stream.Content.ReadAsStreamAsync(Cancel));
        Assert.Equal(": connected", await lines.ReadLineAsync(Cancel));
    }
}
