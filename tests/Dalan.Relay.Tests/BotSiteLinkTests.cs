using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>REL-65: a bot linked to a site of its builder (the PC of the Dalan console).</summary>
public class BotSiteLinkTests(PostgresServer postgres)
{
    private const string AdminPhone = "09129990001";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private sealed record World(DalanApp App, HttpClient Admin, HttpClient Builder) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private async Task<World> StartAsync()
    {
        var app = await RelayApp.StartAsync(postgres, ("Identity:AdminPhones", AdminPhone), ("Sites:Domain", "sites.test"), ("Sites:Scheme", "https"));
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        var builder = await BuilderAsync(app, admin, "Builder");
        return new World(app, admin, builder);
    }

    private static async Task<HttpClient> BuilderAsync(DalanApp app, HttpClient admin, string name)
    {
        var (browser, userId) = await app.LoginAsync(name);
        (await admin.PostAsJsonAsync($"/api/admin/users/{userId}/builder", new { approve = true }, Cancel)).EnsureSuccessStatusCode();
        return browser;
    }

    private static async Task<long> BotAsync(HttpClient builder, string username)
    {
        var made = await builder.PostAsJsonAsync("/api/builder/bots", new { username, name = username }, Cancel);
        made.EnsureSuccessStatusCode();
        return (await made.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetInt64();
    }

    private static async Task<long> SiteAsync(HttpClient builder, string name)
    {
        var made = await builder.PostAsJsonAsync("/api/sites", new { name }, Cancel);
        made.EnsureSuccessStatusCode();
        return (await made.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetInt64();
    }

    private static Task<HttpResponseMessage> LinkAsync(HttpClient builder, long botId, string? site) =>
        builder.PutAsJsonAsync($"/api/builder/bots/{botId}/site", new { site }, Cancel);

    private static async Task<string?> SiteOfAsync(HttpClient builder, long botId) =>
        (await builder.JsonAsync($"/api/builder/bots/{botId}")).GetProperty("site").GetString();

    [Fact]
    [Trait("Rule", "REL-65")]
    public async Task REL65_two_bots_link_to_one_site()
    {
        await using var world = await StartAsync();
        await SiteAsync(world.Builder, "homepc");
        var work = await BotAsync(world.Builder, "workbot");
        var home = await BotAsync(world.Builder, "homebot");
        Assert.Null(await SiteOfAsync(world.Builder, work));

        var first = await LinkAsync(world.Builder, work, "homepc");
        (await LinkAsync(world.Builder, home, "HomePC")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("homepc", (await first.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("site").GetString());
        Assert.Equal("homepc", await SiteOfAsync(world.Builder, work));
        Assert.Equal("homepc", await SiteOfAsync(world.Builder, home));
        var audit = (await world.Admin.JsonAsync("/api/admin/audit")).GetProperty("rows").EnumerateArray()
            .Select(r => r.GetProperty("action").GetString()).ToList();
        Assert.Contains("bot.site", audit);
    }

    [Fact]
    [Trait("Rule", "REL-65")]
    public async Task REL65_another_builders_site_or_no_site_is_404()
    {
        await using var world = await StartAsync();
        var other = await BuilderAsync(world.App, world.Admin, "Other");
        await SiteAsync(other, "theirpc");
        var bot = await BotAsync(world.Builder, "workbot");

        foreach (var site in new[] { "theirpc", "nosuchsite" })
        {
            var response = await LinkAsync(world.Builder, bot, site);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("site_not_found", await response.ErrorCodeAsync());
        }

        Assert.Null(await SiteOfAsync(world.Builder, bot));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await world.Builder.PutAsJsonAsync($"/api/builder/bots/{bot}/site", new { name = "x" }, Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-65")]
    public async Task REL65_unlink_and_a_deleted_site_leave_no_link()
    {
        await using var world = await StartAsync();
        var siteId = await SiteAsync(world.Builder, "homepc");
        var work = await BotAsync(world.Builder, "workbot");
        var home = await BotAsync(world.Builder, "homebot");
        (await LinkAsync(world.Builder, work, "homepc")).EnsureSuccessStatusCode();
        (await LinkAsync(world.Builder, home, "homepc")).EnsureSuccessStatusCode();

        (await LinkAsync(world.Builder, work, null)).EnsureSuccessStatusCode();
        (await world.Builder.DeleteAsync($"/api/sites/{siteId}", Cancel)).EnsureSuccessStatusCode();

        Assert.Null(await SiteOfAsync(world.Builder, work));
        Assert.Null(await SiteOfAsync(world.Builder, home));
    }

    [Fact]
    [Trait("Rule", "REL-65")]
    public async Task REL65_a_name_taken_again_by_another_builder_is_not_shown()
    {
        await using var world = await StartAsync();
        var siteId = await SiteAsync(world.Builder, "homepc");
        var bot = await BotAsync(world.Builder, "workbot");
        (await LinkAsync(world.Builder, bot, "homepc")).EnsureSuccessStatusCode();
        (await world.Builder.DeleteAsync($"/api/sites/{siteId}", Cancel)).EnsureSuccessStatusCode();
        var other = await BuilderAsync(world.App, world.Admin, "Other");

        await SiteAsync(other, "homepc");

        Assert.Null(await SiteOfAsync(world.Builder, bot));
    }

    private static async Task<JsonElement> FoundAsync(HttpClient client, string username) =>
        await client.JsonAsync($"/api/bots/by-username/{username}");

    private static bool HasConsole(JsonElement bot) => bot.TryGetProperty("console_url", out _);

    [Fact]
    [Trait("Rule", "REL-67")]
    public async Task REL67_the_builder_of_a_linked_bot_gets_the_console_address_public_or_private()
    {
        await using var world = await StartAsync();
        await SiteAsync(world.Builder, "homepc");
        var bot = await BotAsync(world.Builder, "mypcbot");
        var unlinked = await BotAsync(world.Builder, "otherbot");
        (await LinkAsync(world.Builder, bot, "homepc")).EnsureSuccessStatusCode();
        var (stranger, _) = await world.App.LoginAsync("Stranger");

        Assert.Equal("https://homepc.sites.test", (await FoundAsync(world.Builder, "mypcbot")).GetProperty("console_url").GetString());
        Assert.False(HasConsole(await FoundAsync(stranger, "mypcbot")), "another user never gets it");
        Assert.False(HasConsole(await FoundAsync(world.Builder, "otherbot")), "a bot with no site has none");
        _ = unlinked;

        (await world.Builder.PutAsJsonAsync($"/api/builder/bots/{bot}/visibility", new { @private = true }, Cancel)).EnsureSuccessStatusCode();

        Assert.Equal("https://homepc.sites.test", (await FoundAsync(world.Builder, "mypcbot")).GetProperty("console_url").GetString());
    }

    [Fact]
    [Trait("Rule", "REL-67")]
    public async Task REL67_no_console_address_when_the_site_is_gone()
    {
        await using var world = await StartAsync();
        var siteId = await SiteAsync(world.Builder, "homepc");
        var bot = await BotAsync(world.Builder, "mypcbot");
        (await LinkAsync(world.Builder, bot, "homepc")).EnsureSuccessStatusCode();
        (await world.Builder.PutAsJsonAsync($"/api/builder/bots/{bot}/visibility", new { @private = true }, Cancel)).EnsureSuccessStatusCode();

        (await world.Builder.DeleteAsync($"/api/sites/{siteId}", Cancel)).EnsureSuccessStatusCode();

        Assert.False(HasConsole(await FoundAsync(world.Builder, "mypcbot")));
    }
}
