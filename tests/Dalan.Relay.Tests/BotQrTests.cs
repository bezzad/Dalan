using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>REL-60: the QR code of a bot's link, for the bot's details in the chat (CLI-115).</summary>
public class BotQrTests(PostgresServer postgres)
{
    private const string AdminPhone = "09129990001";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Rule", "REL-60")]
    public async Task REL60_a_user_gets_the_qr_of_the_bot_link_as_svg()
    {
        await using var app = await RelayApp.StartAsync(postgres,
            [("Identity:AdminPhones", AdminPhone), ("Admin:SiteUrl", "https://dalanet.ir/")]);
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        var (builder, builderId) = await app.LoginAsync("Builder");
        (await admin.PostAsJsonAsync($"/api/admin/users/{builderId}/builder", new { approve = true }, Cancel)).EnsureSuccessStatusCode();
        var made = await (await builder.PostAsJsonAsync("/api/builder/bots", new { username = "game_bot", name = "Game" }, Cancel))
            .Content.ReadFromJsonAsync<JsonElement>(Cancel);
        var botId = made.GetProperty("id").GetInt64();
        var (user, _) = await app.LoginAsync("Reader");

        var response = await user.GetAsync($"/api/bots/{botId}/qr", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/svg+xml", response.Content.Headers.ContentType?.MediaType);
        var svg = await response.Content.ReadAsStringAsync(Cancel);
        Assert.StartsWith("<svg", svg.TrimStart(), StringComparison.Ordinal);
        Assert.Contains("viewBox", svg, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await user.GetAsync("/api/bots/999999/qr", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Browser().GetAsync($"/api/bots/{botId}/qr", Cancel)).StatusCode);
    }
}
