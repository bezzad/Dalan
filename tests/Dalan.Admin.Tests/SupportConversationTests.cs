using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Admin.Data;
using Dalan.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Dalan.Admin.Tests;

public class SupportConversationTests(PostgresServer postgres)
{
    [Fact]
    [Trait("Rule", "SUP-01")]
    [Trait("Rule", "ADM-17")]
    public async Task Topics_are_separate_and_only_the_owner_can_read_or_write()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var owner = DalanApp.From(await app.LoginByEmailAsync("owner@example.com"), "203.0.113.11:40000");
        var stranger = await app.LoginByEmailAsync("stranger@example.com");
        var installId = await StartAsync(owner, "Install", "Install failed");
        var domainId = await StartAsync(owner, "Domain", "Domain failed");
        Assert.NotEqual(installId, domainId);

        var path = $"/api/support/{installId}";
        await ReplyAsync(owner, path, "Here is the error");
        var list = (await owner.JsonAsync("/api/support")).Rows();
        Assert.Contains(list, row => row.GetProperty("preview").GetString() == "Here is the error");
        Assert.Equal(["Install failed", "Here is the error"], await HistoryAsync(owner, path));
        Assert.Equal(["Domain failed"], await HistoryAsync(owner, $"/api/support/{domainId}"));

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(path, AdminApp.Cancel)).StatusCode);
        var forged = await stranger.PostAsJsonAsync($"{path}/replies",
            new { text = "Forged", user_id = (await owner.JsonAsync("/api/me")).GetProperty("id").GetInt64() }, AdminApp.Cancel);
        Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
        Assert.Equal(["Install failed", "Here is the error"], await HistoryAsync(owner, path));
    }

    [Fact]
    [Trait("Rule", "ADM-18")]
    public async Task Migration_preserves_legacy_message_and_read_state()
    {
        var connection = await postgres.NewEmptyDatabaseAsync();
        var options = new DbContextOptionsBuilder<AdminDb>()
            .UseNpgsql(connection, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", AdminDb.Schema))
            .UseSnakeCaseNamingConvention().Options;
        await using (var before = new AdminDb(options))
        {
            await before.GetService<IMigrator>().MigrateAsync("20261128173210_SiteStats", AdminApp.Cancel);
            await before.Database.ExecuteSqlRawAsync("""
                INSERT INTO admin.contact_messages (id, email, text, address, port, at, read)
                VALUES (42, 'guest@example.com', 'Legacy body', '203.0.113.9', 40000, '2026-11-28 12:00Z', true)
                """, AdminApp.Cancel);
        }

        await using var app = new DalanApp(connection, new Dictionary<string, string> { ["Identity:AdminPhones"] = AdminApp.AdminPhone });
        await app.ReadyAsync();
        var (admin, _) = await app.AdminAsync();
        var row = Assert.Single((await admin.JsonAsync("/api/admin/contact")).Rows());
        Assert.Equal(42, row.GetProperty("id").GetInt64());
        Assert.True(row.GetProperty("read").GetBoolean());
        Assert.Equal(["Legacy body"], await HistoryAsync(admin, "/api/admin/support/42"));

        var (user, _) = await app.LoginAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/support/42", AdminApp.Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "SUP-03")]
    public async Task Verified_guest_history_is_recovered_once_on_another_device()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        await SeedGuestHistoryAsync(app);
        var account = await app.LoginByEmailAsync("owner@example.com");
        var reads = await Task.WhenAll(account.JsonAsync("/api/support"), account.JsonAsync("/api/support"));
        foreach (var read in reads)
        {
            var topic = Assert.Single(read.Rows());
            Assert.Equal(42, topic.GetProperty("id").GetInt64());
            Assert.True(topic.GetProperty("resolved").GetBoolean());
        }
        Assert.Equal(["Guest history", "Dalan replied"], await HistoryAsync(account, "/api/support/42"));
    }

    [Fact]
    [Trait("Rule", "SUP-03")]
    public async Task On_a_shared_browser_the_account_must_prove_the_matching_guest_email()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        await SeedGuestHistoryAsync(app);
        var (account, _) = await app.LoginAsync();
        account.DefaultRequestHeaders.Add("Cookie", "dalan.support.42=previous-visitor");
        Assert.Empty((await account.JsonAsync("/api/support")).Rows());

        DalanApp.From(account, "203.0.113.12:40000");
        using var request = await account.PostAsJsonAsync("/api/account/email", new { email = "owner@example.com" }, AdminApp.Cancel);
        request.EnsureSuccessStatusCode();
        Assert.Empty((await account.JsonAsync("/api/support")).Rows());

        var link = new Uri(app.Email.Links[^1].Link);
        using var proof = await app.Browser().PostAsJsonAsync("/api/auth/email/link", new { token = link.Query["?token=".Length..] }, AdminApp.Cancel);
        proof.EnsureSuccessStatusCode();
        Assert.Equal(42, Assert.Single((await account.JsonAsync("/api/support")).Rows()).GetProperty("id").GetInt64());
    }

    private static Task SeedGuestHistoryAsync(DalanApp app) => PostgresServer.ExecuteAsync(app.ConnectionString, """
        INSERT INTO admin.contact_messages (id, email, text, address, at, read, guest_verified_at, resolved_at)
        VALUES (42, 'owner@example.com', 'Guest history', '203.0.113.9', now(), true, now(), now()),
               (43, 'owner@example.com', 'Unverified legacy message', '203.0.113.9', now(), true, null, null);
        INSERT INTO admin.support_replies (conversation_id, text, at, admin_id) VALUES (42, 'Dalan replied', now(), 99);
        """);

    private static async Task<long> StartAsync(HttpClient owner, string subject, string text)
    {
        using var response = await owner.PostAsJsonAsync("/api/contact", new { subject, text }, AdminApp.Cancel);
        return (await response.JsonAsync()).GetProperty("id").GetInt64();
    }

    private static async Task ReplyAsync(HttpClient owner, string path, string text)
    {
        using var response = await owner.PostAsJsonAsync($"{path}/replies", new { text }, AdminApp.Cancel);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<string?[]> HistoryAsync(HttpClient browser, string path) =>
        [.. (await browser.JsonAsync(path)).Rows("messages").Select(row => row.GetProperty("text").GetString())];
}
