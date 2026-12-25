using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Relay.Data;
using Dalan.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Dalan.Relay.Tests;

public class ShowcaseTests(PostgresServer postgres)
{
    private const string AdminPhone = "09129990001";

    /// <summary>The 8 bytes every PNG starts with, then some data.</summary>
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private sealed record World(DalanApp App, HttpClient Admin, HttpClient Builder) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private async Task<World> StartAsync(params (string Key, string Value)[] settings)
    {
        var app = await RelayApp.StartAsync(postgres, [.. settings, ("Identity:AdminPhones", AdminPhone)]);
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        var (builder, builderId) = await app.LoginAsync("Builder");
        (await admin.PostAsJsonAsync($"/api/admin/users/{builderId}/builder", new { approve = true }, Cancel)).EnsureSuccessStatusCode();
        return new World(app, admin, builder);
    }

    private static async Task<long> CreateBotAsync(HttpClient builder, string username)
    {
        var response = await builder.PostAsJsonAsync("/api/builder/bots", new { username, name = $"Name of {username}" }, Cancel);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetInt64();
    }

    private static Task<HttpResponseMessage> AskAsync(HttpClient builder, long botId, string category = "games", string description = "A fun game") =>
        builder.PutAsJsonAsync($"/api/builder/bots/{botId}/showcase", new { description, category }, Cancel);

    private static Task<HttpResponseMessage> IconAsync(HttpClient builder, long botId, byte[] bytes, string type = "image/png")
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        return builder.PutAsync($"/api/builder/bots/{botId}/showcase/icon", content, Cancel);
    }

    private static Task<HttpResponseMessage> ReviewAsync(HttpClient admin, long botId, bool approve) =>
        admin.PostAsJsonAsync($"/api/admin/showcase/{botId}", new { approve }, Cancel);

    /// <summary>A bot asked and the admin approved it.</summary>
    private static async Task<long> ListedBotAsync(World world, string username, string category = "games")
    {
        var botId = await CreateBotAsync(world.Builder, username);
        (await AskAsync(world.Builder, botId, category)).EnsureSuccessStatusCode();
        (await ReviewAsync(world.Admin, botId, approve: true)).EnsureSuccessStatusCode();
        return botId;
    }

    /// <summary>The public list, asked with no session.</summary>
    private static async Task<JsonElement[]> PublicAsync(DalanApp app, string query = "") =>
        [.. (await app.CreateClient().JsonAsync($"/api/showcase{query}")).GetProperty("bots").EnumerateArray()];

    private static async Task<JsonElement?> OwnEntryAsync(HttpClient builder, long botId)
    {
        var bot = (await builder.JsonAsync("/api/builder/bots")).GetProperty("bots").EnumerateArray()
            .Single(b => b.GetProperty("id").GetInt64() == botId);
        var showcase = bot.GetProperty("showcase");
        return showcase.ValueKind == JsonValueKind.Null ? null : showcase;
    }

    [Fact]
    [Trait("Rule", "REL-40")]
    public async Task REL40_builder_asks_and_the_entry_is_pending()
    {
        await using var world = await StartAsync();
        var botId = await CreateBotAsync(world.Builder, "game_bot");
        Assert.Null(await OwnEntryAsync(world.Builder, botId));

        var response = await AskAsync(world.Builder, botId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = (await OwnEntryAsync(world.Builder, botId))!.Value;
        Assert.Equal("pending", entry.GetProperty("state").GetString());
        Assert.Equal("A fun game", entry.GetProperty("description").GetString());
        Assert.Equal("games", entry.GetProperty("category").GetString());
        Assert.False(entry.GetProperty("icon").GetBoolean());
        var audit = (await world.Admin.JsonAsync("/api/admin/audit")).GetProperty("rows").EnumerateArray()
            .Select(r => r.GetProperty("action").GetString());
        Assert.Contains("showcase.request", audit);
    }

    [Fact]
    [Trait("Rule", "REL-40")]
    public async Task REL40_a_change_goes_back_to_review()
    {
        await using var world = await StartAsync();
        var botId = await ListedBotAsync(world, "game_bot");
        Assert.Single(await PublicAsync(world.App));

        (await AskAsync(world.Builder, botId, description: "A new text")).EnsureSuccessStatusCode();

        Assert.Equal("pending", (await OwnEntryAsync(world.Builder, botId))!.Value.GetProperty("state").GetString());
        Assert.Empty(await PublicAsync(world.App));
    }

    [Theory]
    [Trait("Rule", "REL-40")]
    [InlineData("casino", "A fun game")]
    [InlineData("games", "")]
    [InlineData("games", "ABCDEFGHIJK")]
    public async Task REL40_bad_category_or_description_gets_400(string category, string description)
    {
        await using var world = await StartAsync(("Relay:MaxBotDescriptionLength", "10"));
        var botId = await CreateBotAsync(world.Builder, "game_bot");

        var response = await AskAsync(world.Builder, botId, category, description);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_request", await response.ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "REL-40")]
    public async Task REL40_another_owners_bot_gets_404()
    {
        await using var world = await StartAsync();
        var botId = await CreateBotAsync(world.Builder, "game_bot");
        var (other, otherId) = await world.App.LoginAsync("Other");
        (await world.Admin.PostAsJsonAsync($"/api/admin/users/{otherId}/builder", new { approve = true }, Cancel)).EnsureSuccessStatusCode();

        var response = await AskAsync(other, botId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("bot_not_found", await response.ErrorCodeAsync());
        Assert.Null(await OwnEntryAsync(world.Builder, botId));
    }

    [Fact]
    [Trait("Rule", "REL-41")]
    public async Task REL41_icon_through_the_old_address_is_the_bot_icon_and_keeps_the_state()
    {
        await using var world = await StartAsync();
        var botId = await ListedBotAsync(world, "game_bot");

        var response = await IconAsync(world.Builder, botId, Png, "application/octet-stream");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = (await OwnEntryAsync(world.Builder, botId))!.Value;
        Assert.True(entry.GetProperty("icon").GetBoolean());
        Assert.Equal("listed", entry.GetProperty("state").GetString());
        var icon = await world.Builder.GetAsync($"/api/builder/bots/{botId}/showcase/icon", Cancel);
        Assert.Equal("image/png", icon.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await icon.Content.ReadAsByteArrayAsync(Cancel));
        var seenByAdmin = await world.Admin.GetAsync($"/api/builder/bots/{botId}/showcase/icon", Cancel);
        Assert.Equal(HttpStatusCode.OK, seenByAdmin.StatusCode);
        Assert.Equal(Png, await world.App.CreateClient().GetByteArrayAsync($"/api/showcase/{botId}/icon", Cancel));
        Assert.Equal(Png, await world.App.CreateClient().GetByteArrayAsync($"/api/bots/{botId}/icon", Cancel));
    }

    [Theory]
    [Trait("Rule", "REL-41")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>", "image/svg+xml")]
    [InlineData("just a text", "image/png")]
    [InlineData("", "image/png")]
    public async Task REL41_not_an_image_gets_400(string body, string type)
    {
        await using var world = await StartAsync();
        var botId = await CreateBotAsync(world.Builder, "game_bot");
        (await AskAsync(world.Builder, botId)).EnsureSuccessStatusCode();

        var response = await IconAsync(world.Builder, botId, System.Text.Encoding.UTF8.GetBytes(body), type);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_icon", await response.ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "REL-41")]
    public async Task REL41_too_big_icon_gets_400()
    {
        await using var world = await StartAsync(("Relay:MaxBotIconKb", "1"));
        var botId = await CreateBotAsync(world.Builder, "game_bot");
        (await AskAsync(world.Builder, botId)).EnsureSuccessStatusCode();

        var response = await IconAsync(world.Builder, botId, [.. Png, .. new byte[2048]]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_icon", await response.ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "REL-41")]
    public async Task REL41_icon_needs_no_showcase_entry()
    {
        await using var world = await StartAsync();
        var botId = await CreateBotAsync(world.Builder, "game_bot");

        var response = await IconAsync(world.Builder, botId, Png);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await OwnEntryAsync(world.Builder, botId));
        Assert.Equal(Png, await world.Builder.GetByteArrayAsync($"/api/builder/bots/{botId}/showcase/icon", Cancel));
        Assert.Equal(HttpStatusCode.NotFound, (await world.App.CreateClient().GetAsync($"/api/showcase/{botId}/icon", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-41")]
    public async Task REL41_icons_saved_with_a_showcase_entry_move_to_the_bot()
    {
        var database = await postgres.NewEmptyDatabaseAsync();
        var options = new DbContextOptionsBuilder<RelayDb>()
            .UseNpgsql(database, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", RelayDb.Schema))
            .UseSnakeCaseNamingConvention().ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)).Options;
        await using (var db = new RelayDb(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261120150640_BotDelete", Cancel);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO relay.bots (username, name, owner_user_id, token_hash, created_at, commands)
                VALUES ('game_bot', 'Game', 1, '\x01', now(), '[]'), ('plain_bot', 'Plain', 1, '\x02', now(), '[]');
                INSERT INTO relay.showcase (bot_id, description, category, icon, icon_type, state, updated_at)
                VALUES ((SELECT id FROM relay.bots WHERE username = 'game_bot'), 'A game', 'games', '\x89504e470d0a1a0a01', 'image/png', 1, now()),
                       ((SELECT id FROM relay.bots WHERE username = 'plain_bot'), 'Refused', 'games', '\x89504e470d0a1a0a02', 'image/png', 2, now());
                """, Cancel);
        }

        await using (var db = new RelayDb(options)) await db.Database.MigrateAsync(Cancel);

        await using var after = new RelayDb(options);
        var game = await after.Bots.AsNoTracking().SingleAsync(b => b.Username == "game_bot", Cancel);
        var plain = await after.Bots.AsNoTracking().SingleAsync(b => b.Username == "plain_bot", Cancel);
        Assert.Equal(Png[..9], game.Icon![..9]);
        Assert.Equal(("image/png", 1), (game.IconType, game.IconVersion));
        // A refused (or pending) icon was never public, so it does not become the public bot icon.
        Assert.Equal((null, 0), (plain.IconType, plain.IconVersion));
    }

    [Fact]
    [Trait("Rule", "REL-42")]
    public async Task REL42_leaving_removes_the_bot_and_its_icon_at_once()
    {
        await using var world = await StartAsync();
        var botId = await CreateBotAsync(world.Builder, "game_bot");
        (await AskAsync(world.Builder, botId)).EnsureSuccessStatusCode();
        (await IconAsync(world.Builder, botId, Png)).EnsureSuccessStatusCode();
        (await ReviewAsync(world.Admin, botId, approve: true)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await world.App.CreateClient().GetAsync($"/api/showcase/{botId}/icon", Cancel)).StatusCode);

        var response = await world.Builder.DeleteAsync($"/api/builder/bots/{botId}/showcase", Cancel);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await PublicAsync(world.App));
        Assert.Equal(HttpStatusCode.NotFound, (await world.App.CreateClient().GetAsync($"/api/showcase/{botId}/icon", Cancel)).StatusCode);
        Assert.Null(await OwnEntryAsync(world.Builder, botId));
    }

    [Fact]
    [Trait("Rule", "REL-43")]
    public async Task REL43_only_listed_bots_are_public()
    {
        await using var world = await StartAsync();
        var listed = await ListedBotAsync(world, "listed_bot");
        (await IconAsync(world.Builder, listed, Png)).EnsureSuccessStatusCode();
        (await ReviewAsync(world.Admin, listed, approve: true)).EnsureSuccessStatusCode();
        var pending = await CreateBotAsync(world.Builder, "pending_bot");
        (await AskAsync(world.Builder, pending)).EnsureSuccessStatusCode();
        var refused = await CreateBotAsync(world.Builder, "refused_bot");
        (await AskAsync(world.Builder, refused)).EnsureSuccessStatusCode();
        (await ReviewAsync(world.Admin, refused, approve: false)).EnsureSuccessStatusCode();
        await CreateBotAsync(world.Builder, "private_bot");

        var bot = Assert.Single(await PublicAsync(world.App));

        Assert.Equal(listed, bot.GetProperty("id").GetInt64());
        Assert.Equal("listed_bot", bot.GetProperty("username").GetString());
        Assert.Equal("Name of listed_bot", bot.GetProperty("name").GetString());
        Assert.Equal("A fun game", bot.GetProperty("description").GetString());
        Assert.Equal("games", bot.GetProperty("category").GetString());
        Assert.True(bot.GetProperty("icon").GetBoolean());
        var icon = await world.App.CreateClient().GetAsync($"/api/showcase/{listed}/icon", Cancel);
        Assert.Equal(Png, await icon.Content.ReadAsByteArrayAsync(Cancel));
        Assert.Equal(HttpStatusCode.NotFound, (await world.App.CreateClient().GetAsync($"/api/showcase/{pending}/icon", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-43")]
    public async Task REL43_the_answer_has_the_categories_of_the_setting()
    {
        await using var world = await StartAsync(("Relay:ShowcaseCategories", "games, tools"));

        var body = await world.App.CreateClient().JsonAsync("/api/showcase");

        Assert.Equal("games,tools", string.Join(",", body.GetProperty("categories").EnumerateArray().Select(c => c.GetString())));
    }

    [Fact]
    [Trait("Rule", "REL-43")]
    public async Task REL43_suspended_bot_is_hidden()
    {
        await using var world = await StartAsync();
        var botId = await ListedBotAsync(world, "game_bot");
        (await IconAsync(world.Builder, botId, Png)).EnsureSuccessStatusCode();
        (await ReviewAsync(world.Admin, botId, approve: true)).EnsureSuccessStatusCode();

        (await world.Admin.PostAsJsonAsync($"/api/admin/bots/{botId}/suspend", new { suspended = true }, Cancel)).EnsureSuccessStatusCode();

        Assert.Empty(await PublicAsync(world.App));
        Assert.Equal(HttpStatusCode.NotFound, (await world.App.CreateClient().GetAsync($"/api/showcase/{botId}/icon", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-43")]
    public async Task REL43_one_category_page_by_page()
    {
        await using var world = await StartAsync(("Relay:ShowcasePageSize", "1"));
        var first = await ListedBotAsync(world, "first_game");
        await ListedBotAsync(world, "some_tool", "tools");
        var second = await ListedBotAsync(world, "second_game");

        var page1 = Assert.Single(await PublicAsync(world.App, "?category=games"));
        var page2 = Assert.Single(await PublicAsync(world.App, $"?category=games&after={page1.GetProperty("id").GetInt64()}"));

        Assert.Equal(first, page1.GetProperty("id").GetInt64());
        Assert.Equal(second, page2.GetProperty("id").GetInt64());
        Assert.Empty(await PublicAsync(world.App, $"?category=games&after={second}"));
    }

    [Fact]
    [Trait("Rule", "REL-43")]
    public async Task REL43_pages_follow_the_admins_order_and_each_bot_comes_once()
    {
        await using var world = await StartAsync(("Relay:ShowcasePageSize", "1"));
        var a = await ListedBotAsync(world, "a_bot");
        var b = await ListedBotAsync(world, "b_bot");
        var c = await ListedBotAsync(world, "c_bot");
        for (var i = 0; i < 2; i++)
            (await world.Admin.PostAsJsonAsync($"/api/admin/showcase/bots/{c}/move", new { up = true }, Cancel)).EnsureSuccessStatusCode();

        var seen = new List<long>();
        while (await PublicAsync(world.App, seen.Count == 0 ? "" : $"?after={seen[^1]}") is [var bot]) seen.Add(bot.GetProperty("id").GetInt64());

        Assert.Equal([c, a, b], seen);
    }

    [Fact]
    [Trait("Rule", "ADM-13")]
    public async Task ADM13_a_new_bot_goes_to_the_end_and_a_reviewed_change_keeps_its_place()
    {
        await using var world = await StartAsync();
        var late = await CreateBotAsync(world.Builder, "late_bot");
        var first = await ListedBotAsync(world, "first_bot");
        var second = await ListedBotAsync(world, "second_bot");
        (await AskAsync(world.Builder, late)).EnsureSuccessStatusCode();
        (await ReviewAsync(world.Admin, late, approve: true)).EnsureSuccessStatusCode();
        Assert.Equal([first, second, late], await IdsAsync(world.App));

        (await AskAsync(world.Builder, first, description: "A new text")).EnsureSuccessStatusCode();
        (await ReviewAsync(world.Admin, first, approve: true)).EnsureSuccessStatusCode();
        Assert.Equal([first, second, late], await IdsAsync(world.App));

        (await ReviewAsync(world.Admin, first, approve: false)).EnsureSuccessStatusCode();
        Assert.Equal("refused", (await OwnEntryAsync(world.Builder, first))!.Value.GetProperty("state").GetString());
        (await AskAsync(world.Builder, first)).EnsureSuccessStatusCode();
        (await ReviewAsync(world.Admin, first, approve: true)).EnsureSuccessStatusCode();
        Assert.Equal([second, late, first], await IdsAsync(world.App));
    }

    private static async Task<long[]> IdsAsync(DalanApp app) => [.. (await PublicAsync(app)).Select(b => b.GetProperty("id").GetInt64())];

    [Fact]
    [Trait("Rule", "REL-43")]
    public async Task REL43_bots_listed_before_the_order_keep_their_order_by_id()
    {
        var database = await postgres.NewEmptyDatabaseAsync();
        var options = new DbContextOptionsBuilder<RelayDb>()
            .UseNpgsql(database, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", RelayDb.Schema))
            .UseSnakeCaseNamingConvention().ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)).Options;
        await using (var db = new RelayDb(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261217120000_BotPasskey", Cancel);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO relay.bots (username, name, owner_user_id, token_hash, created_at, commands)
                VALUES ('a_bot', 'A', 1, '\x01', now(), '[]'), ('b_bot', 'B', 1, '\x02', now(), '[]'), ('c_bot', 'C', 1, '\x03', now(), '[]');
                INSERT INTO relay.showcase (bot_id, description, category, state, updated_at)
                SELECT id, name, 'games', CASE username WHEN 'b_bot' THEN 0 ELSE 1 END, now() FROM relay.bots ORDER BY id DESC;
                """, Cancel);
        }

        await using var after = new RelayDb(options);
        await after.Database.MigrateAsync(Cancel);

        // Only a listed bot has a place; an old program that knows no place still writes its rows.
        var placed = await after.Database.SqlQueryRaw<string>(
            "SELECT b.username AS \"Value\" FROM relay.showcase s JOIN relay.bots b ON b.id = s.bot_id WHERE s.position IS NOT NULL ORDER BY s.position")
            .ToListAsync(Cancel);
        Assert.Equal(["a_bot", "c_bot"], placed);
        await after.Database.ExecuteSqlRawAsync("UPDATE relay.showcase SET state = 1, reviewed_at = now() WHERE position IS NULL", Cancel);
    }

    [Fact]
    [Trait("Rule", "REL-43")]
    public async Task REL43_bad_after_gets_400()
    {
        await using var world = await StartAsync();

        var response = await world.App.CreateClient().GetAsync("/api/showcase?after=abc", Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>A PNG header of 512 by 512: a picture has a size (ADM-38), an icon needs none.</summary>
    private static readonly byte[] Square = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 2, 0, 0, 0, 2, 0];

    [Fact]
    [Trait("Rule", "REL-73")]
    public async Task REL73_a_bots_showcase_picture_is_public_only_while_the_bot_is_listed()
    {
        await using var world = await StartAsync();
        var botId = await ListedBotAsync(world, "game_bot");
        (await IconAsync(world.Builder, botId, Png)).EnsureSuccessStatusCode();
        var visitor = world.App.CreateClient();

        (await world.Admin.PutAsJsonAsync($"/api/admin/showcase/bots/{botId}/pictures",
            new { pictures = new { fa = new { data = Square } }, alt_fa = "تصویر بازی", alt_en = "The game" }, Cancel)).EnsureSuccessStatusCode();

        var bot = Assert.Single(await PublicAsync(world.App));
        var address = bot.GetProperty("en").GetProperty("picture").GetString();
        Assert.Equal(bot.GetProperty("fa").GetProperty("picture").GetString(), address);
        Assert.Equal("The game", bot.GetProperty("en").GetProperty("alt").GetString());
        Assert.Equal("تصویر بازی", bot.GetProperty("fa").GetProperty("alt").GetString());
        var picture = await visitor.GetAsync(address, Cancel);
        Assert.Equal("image/png", picture.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", picture.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.True(picture.Headers.CacheControl?.MaxAge <= TimeSpan.FromMinutes(5));
        Assert.Equal(Square, await picture.Content.ReadAsByteArrayAsync(Cancel));
        // The bot's own icon is what it was.
        Assert.Equal(Png, await visitor.GetByteArrayAsync($"/api/bots/{botId}/icon", Cancel));

        (await world.Admin.PostAsJsonAsync($"/api/admin/bots/{botId}/suspend", new { suspended = true }, Cancel)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync(address, Cancel)).StatusCode);
        (await world.Admin.PostAsJsonAsync($"/api/admin/bots/{botId}/suspend", new { suspended = false }, Cancel)).EnsureSuccessStatusCode();

        // It goes with the builder's own request to leave.
        (await world.Builder.DeleteAsync($"/api/builder/bots/{botId}/showcase", Cancel)).EnsureSuccessStatusCode();
        (await AskAsync(world.Builder, botId)).EnsureSuccessStatusCode();
        (await ReviewAsync(world.Admin, botId, approve: true)).EnsureSuccessStatusCode();
        Assert.Equal(JsonValueKind.Null, Assert.Single(await PublicAsync(world.App)).GetProperty("fa").ValueKind);
    }
}
