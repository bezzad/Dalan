using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Identity.Contracts;
using Dalan.Sites.Data;
using Dalan.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>SITE-25: every admin hears of each new site name, by a reserve or a first claim, and of each new demo; never of a reconnect, and once for a builder and a name.</summary>
public class NewSiteNoticeTests(PostgresServer postgres)
{
    private const string SecondAdminPhone = "09129990002";

    private static async Task<JsonElement[]> NoticesAsync(HttpClient browser) =>
        [.. (await browser.GetFromJsonAsync<JsonElement>("/api/inbox", Cancel)).GetProperty("notices").EnumerateArray()];

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_a_reserve_tells_every_admin()
    {
        await using var app = await StartAsync(postgres, ("Identity:AdminPhones", $"{AdminPhone},{SecondAdminPhone}"));
        var (second, _) = await app.LoginAsync("Second", SecondAdminPhone);
        var (builder, userId, _) = await app.BuilderAsync("Ali");
        var admin = await app.AdminAsync();

        var reserve = await builder.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel);

        Assert.Equal(HttpStatusCode.Created, reserve.StatusCode);
        foreach (var browser in new[] { admin, second })
        {
            var notice = Assert.Single(await NoticesAsync(browser));
            Assert.Contains($"shop.{Domain}", notice.GetProperty("title").GetString(), StringComparison.Ordinal);
            Assert.Contains("Ali", notice.GetProperty("text").GetString(), StringComparison.Ordinal);
            Assert.Contains(userId.ToString(System.Globalization.CultureInfo.InvariantCulture), notice.GetProperty("text").GetString(), StringComparison.Ordinal);
            Assert.Equal($"/dashboard/admin/users/{userId}", notice.GetProperty("link").GetString());
        }

        Assert.Empty(await NoticesAsync(builder));
    }

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_a_first_claim_by_the_agent_tells_the_admin_once()
    {
        await using var app = await StartAsync(postgres);
        var (_, userId, key) = await app.BuilderAsync("Ali");
        var admin = await app.AdminAsync();
        var agent = app.Agent(key);

        await agent.SessionAsync("shop", "blog");
        // Same names again: the agent connects again.
        await agent.SessionAsync("shop");
        (await app.Agent(key).OpenAsync("blog", "shop")).EnsureSuccessStatusCode();

        var titles = (await NoticesAsync(admin)).Select(n => n.GetProperty("title").GetString()).ToArray();
        Assert.Equal(2, titles.Length);
        Assert.Contains(titles, title => title!.Contains($"shop.{Domain}", StringComparison.Ordinal));
        Assert.Contains(titles, title => title!.Contains($"blog.{Domain}", StringComparison.Ordinal));
        Assert.All(await NoticesAsync(admin), notice => Assert.Equal($"/dashboard/admin/users/{userId}", notice.GetProperty("link").GetString()));
    }

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_reserving_an_own_name_again_adds_nothing()
    {
        await using var app = await StartAsync(postgres);
        var (builder, _, _) = await app.BuilderAsync("Ali");
        var admin = await app.AdminAsync();
        (await builder.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel)).EnsureSuccessStatusCode();

        var again = await builder.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Single(await NoticesAsync(admin));
    }

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_a_refused_name_adds_nothing()
    {
        await using var app = await StartAsync(postgres);
        var (builder, _, _) = await app.BuilderAsync("Ali");
        var (other, _, _) = await app.BuilderAsync("Other");
        var admin = await app.AdminAsync();
        (await other.PostAsJsonAsync("/api/sites", new { name = "taken" }, Cancel)).EnsureSuccessStatusCode();
        var before = (await NoticesAsync(admin)).Length;

        var taken = await builder.PostAsJsonAsync("/api/sites", new { name = "taken" }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal(before, (await NoticesAsync(admin)).Length);
    }

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_a_new_demo_tells_the_admin_once()
    {
        await using var app = await StartAsync(postgres, ("Sites:DemoHost", "demo.test"));
        var (_, userId, key) = await app.BuilderAsync("Ali");
        var admin = await app.AdminAsync();

        var demo = await app.Agent(key).PostAsJsonAsync("/api/tunnel/sessions", new { demo = "new" }, Cancel);
        Assert.Equal(HttpStatusCode.OK, demo.StatusCode);
        var id = (await demo.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("demo").GetProperty("id").GetString();
        var notice = Assert.Single(await NoticesAsync(admin));
        Assert.Contains($"demo.test/{id}/", notice.GetProperty("title").GetString(), StringComparison.Ordinal);
        Assert.Contains("Ali", notice.GetProperty("text").GetString(), StringComparison.Ordinal);
        Assert.Equal($"/dashboard/admin/users/{userId}", notice.GetProperty("link").GetString());

        // The agent connects again to its live demo: no new notice.
        (await app.Agent(key).PostAsJsonAsync("/api/tunnel/sessions", new { demo = id }, Cancel)).EnsureSuccessStatusCode();
        Assert.Single(await NoticesAsync(admin));
    }

    private static async Task<long> SiteIdAsync(HttpClient browser, string name) =>
        (await browser.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites").EnumerateArray()
            .Single(site => site.GetProperty("name").GetString() == name).GetProperty("id").GetInt64();

    private static async Task DeleteAsync(HttpClient browser, string name) =>
        (await browser.DeleteAsync($"/api/sites/{await SiteIdAsync(browser, name)}", Cancel)).EnsureSuccessStatusCode();

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_a_deleted_site_made_again_adds_nothing()
    {
        await using var app = await StartAsync(postgres);
        var (builder, _, key) = await app.BuilderAsync("Ali");
        var admin = await app.AdminAsync();
        var agent = app.Agent(key);
        await agent.SessionAsync("shop");

        // The agent still runs, so it makes the deleted site again; a reserve does the same.
        await DeleteAsync(builder, "shop");
        await agent.SessionAsync("shop");
        await DeleteAsync(builder, "shop");
        var reserve = await builder.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel);

        Assert.Equal(HttpStatusCode.Created, reserve.StatusCode);
        Assert.Single(await NoticesAsync(admin));
    }

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_another_builder_who_takes_the_name_is_told_once()
    {
        await using var app = await StartAsync(postgres);
        var (first, _, _) = await app.BuilderAsync("Ali");
        var (second, secondId, _) = await app.BuilderAsync("Other");
        var admin = await app.AdminAsync();
        (await first.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel)).EnsureSuccessStatusCode();
        await DeleteAsync(first, "shop");

        (await second.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel)).EnsureSuccessStatusCode();
        await DeleteAsync(second, "shop");
        (await second.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel)).EnsureSuccessStatusCode();

        var links = (await NoticesAsync(admin)).Select(n => n.GetProperty("link").GetString()).ToArray();
        Assert.Equal(2, links.Length);
        Assert.Single(links, link => link == $"/dashboard/admin/users/{secondId}");
    }

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_claims_at_the_same_moment_tell_once()
    {
        await using var app = await StartAsync(postgres);
        var (builder, _, key) = await app.BuilderAsync("Ali");
        var admin = await app.AdminAsync();

        var answers = await Task.WhenAll(
            app.Agent(key).OpenAsync("shop"),
            app.Agent(key).OpenAsync("shop"),
            builder.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel));

        Assert.Contains(answers, answer => answer.IsSuccessStatusCode);
        Assert.Single(await NoticesAsync(admin));
    }

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_a_merged_account_keeps_the_names_already_told()
    {
        await using var app = await StartAsync(postgres);
        var (gone, goneId, _) = await app.BuilderAsync("Ali");
        var (kept, keptId, _) = await app.BuilderAsync("Other");
        var admin = await app.AdminAsync();
        (await gone.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel)).EnsureSuccessStatusCode();

        foreach (var listener in app.Services.GetServices<IUserMergeListener>())
            await listener.UserMergedAsync(goneId, keptId, Cancel);
        await DeleteAsync(kept, "shop");
        (await kept.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel)).EnsureSuccessStatusCode();

        Assert.Single(await NoticesAsync(admin));
    }

    [Fact]
    [Trait("Rule", "SITE-25")]
    public async Task SITE25_migration_keeps_the_sites_made_before_as_told()
    {
        const string Before = "20261217120000_BotPasskeyChecks";
        var database = await postgres.NewEmptyDatabaseAsync();
        var options = new DbContextOptionsBuilder<SitesDb>()
            .UseNpgsql(database, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", SitesDb.Schema))
            .UseSnakeCaseNamingConvention().ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)).Options;
        await using (var db = new SitesDb(options))
        {
            await db.GetService<IMigrator>().MigrateAsync(Before, Cancel);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO sites.sites (owner_user_id, name, created_at) VALUES (7, 'shop', now()), (8, 'blog', now());", Cancel);
        }

        await using (var db = new SitesDb(options)) await db.Database.MigrateAsync(Cancel);

        Assert.Equal("7 shop,8 blog", await PostgresServer.ScalarAsync<string>(database,
            "SELECT string_agg(concat_ws(' ', owner_user_id, name), ',' ORDER BY owner_user_id) FROM sites.site_notices"));

        await using (var db = new SitesDb(options)) await db.GetService<IMigrator>().MigrateAsync(Before, Cancel);

        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM information_schema.tables WHERE table_name = 'site_notices'"));
    }
}
