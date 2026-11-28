using System.Net.Http.Json;
using Dalan.Testing;

namespace Dalan.Sites.Tests;

public class ConnectedAtTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => SitesApp.Cancel;

    private static Task<string> ConnectedAtAsync(DalanApp app, string name) => PostgresServer.ScalarAsync<string>(app.ConnectionString,
        $"SELECT coalesce(to_char(connected_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI'), 'none') FROM sites.sites WHERE name = '{name}'");

    [Fact]
    [Trait("Rule", "SITE-28")]
    public async Task SITE28_a_site_remembers_its_first_connection()
    {
        await using var app = await SitesApp.StartAsync(postgres);
        var (browser, _, key) = await app.BuilderAsync();
        (await browser.PostAsJsonAsync("/api/sites", new { name = "blog" }, Cancel)).EnsureSuccessStatusCode();
        Assert.Equal("none", await ConnectedAtAsync(app, "blog"));

        (await app.Agent(key).OpenAsync("blog")).EnsureSuccessStatusCode();
        Assert.Equal("2026-11-16 12:00", await ConnectedAtAsync(app, "blog"));

        app.Time.Advance(TimeSpan.FromHours(2));
        (await app.Agent(key).OpenAsync("blog")).EnsureSuccessStatusCode();
        Assert.Equal("2026-11-16 12:00", await ConnectedAtAsync(app, "blog"));
    }
}
