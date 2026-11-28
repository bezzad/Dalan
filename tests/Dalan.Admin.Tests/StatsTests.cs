using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Admin.Tests;

public class StatsTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => AdminApp.Cancel;

    // The test clock is 2026-11-16T12:00Z: 15:30 in Tehran.
    private const string Today = "2026-11-16";

    private static Task<HttpResponseMessage> ViewAsync(HttpClient client, string path) =>
        client.PostAsJsonAsync("/api/views", new { path }, Cancel);

    private static async Task<Dictionary<string, int>> PageViewsAsync(DalanApp app, string day = Today) =>
        JsonSerializer.Deserialize<Dictionary<string, int>>(await PostgresServer.ScalarAsync<string>(app.ConnectionString,
            $"SELECT coalesce(json_object_agg(path, views), '{{}}')::text FROM admin.page_views WHERE day = '{day}'"))!;

    private static Task<int> VisitorsAsync(DalanApp app, string day = Today) =>
        PostgresServer.ScalarAsync<int>(app.ConnectionString, $"SELECT coalesce((SELECT visitors FROM admin.site_days WHERE day = '{day}'), 0)");

    private static JsonElement DayOf(JsonElement stats, string day) =>
        stats.GetProperty("days").EnumerateArray().Single(d => d.GetProperty("day").GetString() == day);

    [Fact]
    [Trait("Rule", "ADM-23")]
    public async Task ADM23_three_views_of_two_pages()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var first = DalanApp.From(app.Browser(), "203.0.113.1:40000");
        var second = DalanApp.From(app.Browser(), "203.0.113.2:40000");

        Assert.Equal(HttpStatusCode.NoContent, (await ViewAsync(first, "/")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ViewAsync(first, "/Guide")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ViewAsync(second, "/")).StatusCode);

        Assert.Equal(new Dictionary<string, int> { ["/"] = 2, ["/guide"] = 1 }, await PageViewsAsync(app));
    }

    [Theory]
    [Trait("Rule", "ADM-23")]
    [InlineData("guide")]
    [InlineData("")]
    [InlineData("/a b")]
    [InlineData("/<script>")]
    public async Task ADM23_a_bad_path_is_refused(string path)
    {
        await using var app = await AdminApp.StartAsync(postgres);

        var response = await ViewAsync(DalanApp.From(app.Browser(), "203.0.113.1:40000"), path);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_path", await response.ErrorCodeAsync());
        Assert.Empty(await PageViewsAsync(app));
    }

    [Fact]
    [Trait("Rule", "ADM-23")]
    public async Task ADM23_a_long_path_is_refused()
    {
        await using var app = await AdminApp.StartAsync(postgres, ("Admin:PagePathMaxLength", "10"));
        var client = DalanApp.From(app.Browser(), "203.0.113.1:40000");

        Assert.Equal(HttpStatusCode.NoContent, (await ViewAsync(client, "/" + new string('a', 9))).StatusCode);
        var response = await ViewAsync(client, "/" + new string('a', 10));

        Assert.Equal("bad_path", await response.ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "ADM-23")]
    public async Task ADM23_past_the_paths_of_a_day_a_new_path_is_other()
    {
        await using var app = await AdminApp.StartAsync(postgres, ("Admin:PagePathsPerDay", "2"));
        var client = DalanApp.From(app.Browser(), "203.0.113.1:40000");

        foreach (var path in new[] { "/", "/guide", "/faq", "/about", "/guide" })
            (await ViewAsync(client, path)).EnsureSuccessStatusCode();

        Assert.Equal(new Dictionary<string, int> { ["/"] = 1, ["/guide"] = 2, ["/other"] = 2 }, await PageViewsAsync(app));
    }

    [Fact]
    [Trait("Rule", "ADM-24")]
    public async Task ADM24_each_address_is_one_visitor_a_day()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var first = DalanApp.From(app.Browser(), "203.0.113.1:40000");
        var second = DalanApp.From(app.Browser(), "203.0.113.2:40001");

        foreach (var path in new[] { "/", "/guide", "/faq" }) (await ViewAsync(first, path)).EnsureSuccessStatusCode();
        (await ViewAsync(second, "/")).EnsureSuccessStatusCode();
        Assert.Equal(2, await VisitorsAsync(app));

        // After midnight in Tehran (20:30Z) the same address is a visitor of the new day.
        app.Time.Advance(TimeSpan.FromHours(9));
        (await ViewAsync(first, "/")).EnsureSuccessStatusCode();
        Assert.Equal(2, await VisitorsAsync(app));
        Assert.Equal(1, await VisitorsAsync(app, "2026-11-17"));
    }

    [Fact]
    [Trait("Rule", "ADM-24")]
    public async Task ADM24_a_view_keeps_nothing_about_the_caller()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (user, _) = await app.LoginAsync("Sara");
        DalanApp.From(user, "203.0.113.7:40000");
        var accessRows = await CountAsync(app, "SELECT count(*) FROM admin.access_log");

        (await ViewAsync(user, "/guide")).EnsureSuccessStatusCode();

        Assert.Equal(accessRows, await CountAsync(app, "SELECT count(*) FROM admin.access_log"));
        var columns = await PostgresServer.ScalarAsync<string[]>(app.ConnectionString, """
            SELECT array_agg(table_name || '.' || column_name ORDER BY 1) FROM information_schema.columns
            WHERE table_schema = 'admin' AND table_name IN ('page_views', 'site_days')
            """);
        Assert.Equal(["page_views.day", "page_views.path", "page_views.views", "site_days.day", "site_days.visitors"], columns);
    }

    private static Task<long> CountAsync(DalanApp app, string sql) => PostgresServer.ScalarAsync<long>(app.ConnectionString, sql);

    [Fact]
    [Trait("Rule", "ADM-25")]
    public async Task ADM25_a_week_of_numbers()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, adminId) = await app.AdminAsync();
        var old = await app.AddUserAsync("Old");
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET created_at = '{app.Time.GetUtcNow().AddDays(-3):O}' WHERE id = {old}");
        var ancient = await app.AddUserAsync("Ancient");
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET created_at = '{app.Time.GetUtcNow().AddDays(-40):O}' WHERE id = {ancient}");
        await app.AddBotAsync("new_bot", adminId);
        var now = app.Time.GetUtcNow();
        await PostgresServer.ExecuteAsync(app.ConnectionString, $"""
            INSERT INTO sites.demos (id, owner_user_id, created_at, expires_at) VALUES ('abc123', {adminId}, '{now:O}', '{now.AddHours(1):O}');
            INSERT INTO sites.sites (owner_user_id, name, created_at) VALUES ({adminId}, 'oldsite', '{now.AddDays(-30):O}');
            """);
        var visitor = DalanApp.From(app.Browser(), "203.0.113.1:40000");
        foreach (var path in new[] { "/", "/guide", "/" }) (await ViewAsync(visitor, path)).EnsureSuccessStatusCode();

        var stats = await admin.JsonAsync("/api/admin/stats?days=7");

        Assert.Equal("Asia/Tehran", stats.GetProperty("time_zone").GetString());
        Assert.Equal(Today, stats.GetProperty("today").GetString());
        var days = stats.GetProperty("days").EnumerateArray().ToList();
        Assert.Equal(7, days.Count);
        Assert.Equal("2026-11-10", days[0].GetProperty("day").GetString());
        Assert.Equal(Today, days[^1].GetProperty("day").GetString());
        var today = days[^1];
        // Only the admin is made today.
        Assert.Equal(1, today.GetProperty("users").GetInt32());
        Assert.Equal(1, today.GetProperty("bots").GetInt32());
        Assert.Equal(1, today.GetProperty("demos").GetInt32());
        Assert.Equal(0, today.GetProperty("sites").GetInt32());
        Assert.Equal(3, today.GetProperty("views").GetInt32());
        Assert.Equal(1, today.GetProperty("visitors").GetInt32());
        Assert.Equal(1, DayOf(stats, "2026-11-13").GetProperty("users").GetInt32());
        Assert.Equal(0, DayOf(stats, "2026-11-12").GetProperty("users").GetInt32());

        var totals = stats.GetProperty("totals");
        Assert.Equal(3, totals.GetProperty("users").GetInt32());
        Assert.Equal(1, totals.GetProperty("bots").GetInt32());
        Assert.Equal(1, totals.GetProperty("sites").GetInt32());
        Assert.Equal(1, totals.GetProperty("demos").GetInt32());
        Assert.Equal(3, totals.GetProperty("views").GetInt32());
        Assert.Equal(1, totals.GetProperty("visitors").GetInt32());

        var top = stats.GetProperty("top_pages").EnumerateArray().Select(p => (p.GetProperty("path").GetString(), p.GetProperty("views").GetInt32()));
        Assert.Equal([("/", 2), ("/guide", 1)], top);
    }

    [Fact]
    [Trait("Rule", "ADM-25")]
    public async Task ADM25_days_are_dates_in_tehran()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        var late = await app.AddUserAsync("Late");
        // 21:00Z on the 15th is 00:30 on the 16th in Tehran.
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET created_at = '2026-11-15T21:00:00Z' WHERE id = {late}");

        var stats = await admin.JsonAsync("/api/admin/stats?days=2");

        Assert.Equal(0, DayOf(stats, "2026-11-15").GetProperty("users").GetInt32());
        // The admin, made now, and the late one.
        Assert.Equal(2, DayOf(stats, Today).GetProperty("users").GetInt32());
    }

    [Theory]
    [Trait("Rule", "ADM-25")]
    [InlineData("0")]
    [InlineData("366")]
    [InlineData("x")]
    public async Task ADM25_a_wrong_range_is_refused(string days)
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();

        var response = await admin.GetAsync($"/api/admin/stats?days={days}", Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_days", await response.ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "ADM-25")]
    public async Task ADM25_only_an_admin_reads_the_stats()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (user, _) = await app.LoginAsync("Sara");

        var response = await user.GetAsync("/api/admin/stats", Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("not_admin", await response.ErrorCodeAsync());
    }
}
