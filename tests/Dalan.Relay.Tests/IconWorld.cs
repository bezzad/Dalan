using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>A builder with one bot, an admin, and a converter of the test (REL-77 to REL-81, SEC-17, SEC-19).</summary>
internal sealed record IconWorld(
    DalanApp App, HttpClient Admin, HttpClient Builder, long BuilderId, long BotId, string Token, IconConverterServer? Converter) : IAsyncDisposable
{
    private const string AdminPhone = "09129990001";

    /// <summary>A shape on the right side only: the left stays clear.</summary>
    public const string Svg = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#0b7a61" d="M12 0h12v24H12z"/></svg>""";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary><paramref name="converter"/> null: no converter on this server.</summary>
    public static async Task<IconWorld> StartAsync(PostgresServer postgres, IconConverterServer? converter, params (string Key, string Value)[] settings)
    {
        if (!settings.Any(s => s.Key == "Relay:IconConverterSocket"))
            settings = [.. settings, ("Relay:IconConverterSocket", converter?.SocketPath ?? Path.Combine(Path.GetTempPath(), "dalan-no-converter.sock"))];
        var app = await RelayApp.StartAsync(postgres,
            [("Identity:AdminPhones", AdminPhone), ("Relay:UserRequestLimit", "10000"), ("Dalan:IpRequestLimit", "10000"), .. settings]);
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        var world = new IconWorld(app, admin, admin, 0, 0, "", converter);
        var (builder, builderId) = await world.NewBuilderAsync("Builder");
        var (botId, token) = await NewBotAsync(builder, "game_bot");
        return world with { Builder = builder, BuilderId = builderId, BotId = botId, Token = token };
    }

    public async Task<(HttpClient Browser, long UserId)> NewBuilderAsync(string name)
    {
        var (builder, builderId) = await App.LoginAsync(name);
        (await Admin.PostAsJsonAsync($"/api/admin/users/{builderId}/builder", new { approve = true }, Cancel)).EnsureSuccessStatusCode();
        return (builder, builderId);
    }

    public static async Task<(long BotId, string Token)> NewBotAsync(HttpClient builder, string username)
    {
        var made = await (await builder.PostAsJsonAsync("/api/builder/bots", new { username, name = "Game" }, Cancel)).Content.ReadFromJsonAsync<JsonElement>(Cancel);
        return (made.GetProperty("id").GetInt64(), made.GetProperty("token").GetString()!);
    }

    public string Address(string rest = "") => $"/api/builder/bots/{BotId}/button-icons{rest}";

    public Task<HttpResponseMessage> PutAsync(string nameAndQuery, byte[] file, HttpClient? client = null) =>
        (client ?? Builder).PutAsync(Address($"/{nameAndQuery}"), new ByteArrayContent(file), Cancel);

    public Task<HttpResponseMessage> PutAsync(string nameAndQuery, string svg = Svg, HttpClient? client = null) =>
        PutAsync(nameAndQuery, Encoding.UTF8.GetBytes(svg), client);

    public Task<HttpResponseMessage> PatchAsync(string name, object body, HttpClient? client = null) =>
        (client ?? Builder).PatchAsJsonAsync(Address($"/{name}"), body, Cancel);

    public Task<HttpResponseMessage> RemoveAsync(string name, HttpClient? client = null) =>
        (client ?? Builder).DeleteAsync(Address($"/{name}"), Cancel);

    /// <summary>The JSON of an answer with this status; another one fails with what the server and the converter said.</summary>
    public async Task<JsonElement> IsAsync(HttpStatusCode status, Task<HttpResponseMessage> call, string about = "")
    {
        var response = await call;
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(response.StatusCode == status, $"{about} expected {(int)status}, got {(int)response.StatusCode}: {text} {Converter?.Failure}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    public Task<JsonElement> AddedAsync(string nameAndQuery, string svg = Svg) => IsAsync(HttpStatusCode.Created, PutAsync(nameAndQuery, svg), nameAndQuery);

    /// <summary>A refusal with this status and code; the message is given back.</summary>
    public async Task<string> RefusedAsync(HttpStatusCode status, string code, Task<HttpResponseMessage> call, string about = "")
    {
        var body = await IsAsync(status, call, about);
        Assert.True(code == body.GetProperty("error").GetString(), $"{about} expected {code}: {body}");
        return body.GetProperty("message").GetString()!;
    }

    /// <summary>The builder's list.</summary>
    public Task<JsonElement> ListAsync() => Builder.JsonAsync(Address());

    public async Task<string[]> NamesAsync() =>
        [.. (await ListAsync()).GetProperty("icons").EnumerateArray().Select(i => i.GetProperty("name").GetString()!)];

    public async Task<int> VersionAsync() => (await ListAsync()).GetProperty("version").GetInt32();

    /// <summary>The picture of an address, asked with no session.</summary>
    public Task<HttpResponseMessage> PictureAsync(string? url) => App.CreateClient().GetAsync(url, Cancel);

    public async Task<TestPng> PixelsAsync(JsonElement icon)
    {
        var response = await PictureAsync(icon.GetProperty("url").GetString());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return TestPng.Read(await response.Content.ReadAsByteArrayAsync(Cancel));
    }

    public Task<long> RowsAsync() =>
        PostgresServer.ScalarAsync<long>(App.ConnectionString, $"SELECT count(*) FROM relay.button_icons WHERE bot_id = {BotId}");

    /// <summary>Icons that were there before, with no upload for each.</summary>
    public Task FillAsync(int count) => PostgresServer.ExecuteAsync(App.ConnectionString, $"""
        INSERT INTO relay.button_icons (bot_id, name, key, tint, image, updated_at)
        SELECT {BotId}, 'old-' || n, 'key-' || n, true, '\x00', now() FROM generate_series(1, {count}) n
        """);

    public Task<string[]> AuditAsync() => PostgresServer.ScalarAsync<string[]>(App.ConnectionString,
        "SELECT coalesce(array_agg(detail ORDER BY id), '{}') FROM admin.audit_log WHERE action = 'bot.button_icon'");

    public async ValueTask DisposeAsync()
    {
        await App.DisposeAsync();
        if (Converter is not null) await Converter.DisposeAsync();
    }
}
