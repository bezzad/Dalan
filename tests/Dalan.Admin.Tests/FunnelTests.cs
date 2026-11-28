using System.Net;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Admin.Tests;

public class FunnelTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => AdminApp.Cancel;

    private static Dictionary<string, int> Steps(JsonElement funnel) =>
        funnel.GetProperty("steps").EnumerateArray().ToDictionary(s => s.GetProperty("step").GetString()!, s => s.GetProperty("users").GetInt32());

    /// <summary>
    /// ADM-26's scenario. The admin joined long ago, so only these three are in the range:
    /// Sara never asked; Reza is a builder whose bot never polled; Mina's bot polled and Ali chatted with it.
    /// </summary>
    private static async Task<(HttpClient Admin, long Reza)> ThreeUsersAsync(DalanApp app)
    {
        var (admin, adminId) = await app.AdminAsync();
        var (ali, aliId) = await app.LoginAsync("Ali");
        foreach (var id in new[] { adminId, aliId })
            await PostgresServer.ExecuteAsync(app.ConnectionString,
                $"UPDATE identity.users SET created_at = '{app.Time.GetUtcNow().AddDays(-40):O}' WHERE id = {id}");

        await app.LoginAsync("Sara");
        var (_, reza) = await app.LoginAsync("Reza");
        var (_, mina) = await app.LoginAsync("Mina");
        foreach (var id in new[] { reza, mina })
            (await admin.PostAsync($"/api/admin/users/{id}/builder", JsonContent(new { approve = true }), Cancel)).EnsureSuccessStatusCode();
        await app.AddBotAsync("reza_bot", reza);
        var (minaBot, _) = await app.AddBotAsync("mina_bot", mina);
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE relay.bots SET last_seen_at = '{app.Time.GetUtcNow():O}' WHERE id = {minaBot}");
        await ali.SayAsync(minaBot, "hello");
        return (admin, reza);
    }

    private static StringContent JsonContent(object body) => new(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json");

    [Fact]
    [Trait("Rule", "ADM-26")]
    public async Task ADM26_how_far_new_users_got()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await ThreeUsersAsync(app);

        var funnel = await admin.JsonAsync("/api/admin/funnel?days=7");

        Assert.Equal(["joined", "asked", "builder", "made", "connected", "used"], Steps(funnel).Keys);
        Assert.Equal([3, 2, 2, 2, 1, 1], Steps(funnel).Values);
        Assert.Equal(JsonValueKind.Null, funnel.GetProperty("stuck").ValueKind);
    }

    [Fact]
    [Trait("Rule", "ADM-26")]
    public async Task ADM26_a_site_or_demo_counts_too()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        var (_, siteOwner) = await app.LoginAsync("Site");
        var (_, demoOwner) = await app.LoginAsync("Demo");
        var now = app.Time.GetUtcNow();
        await PostgresServer.ExecuteAsync(app.ConnectionString, $"""
            INSERT INTO sites.sites (owner_user_id, name, created_at) VALUES ({siteOwner}, 'reserved', '{now:O}');
            INSERT INTO sites.demos (id, owner_user_id, created_at, expires_at) VALUES ('d1', {demoOwner}, '{now:O}', '{now.AddHours(1):O}');
            """);

        var steps = Steps(await admin.JsonAsync("/api/admin/funnel?days=7"));

        // The admin, the site owner and the demo owner joined; the reserved name is made, the demo is made and connected.
        Assert.Equal(3, steps["joined"]);
        Assert.Equal(2, steps["made"]);
        Assert.Equal(1, steps["connected"]);
    }

    [Fact]
    [Trait("Rule", "ADM-26")]
    public async Task ADM26_old_users_are_not_in_it_and_only_an_admin_asks()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, adminId) = await app.AdminAsync();
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET created_at = '{app.Time.GetUtcNow().AddDays(-40):O}' WHERE id = {adminId}");
        var (user, _) = await app.LoginAsync("Sara");

        Assert.Equal(1, Steps(await admin.JsonAsync("/api/admin/funnel?days=30"))["joined"]);
        Assert.Equal(2, Steps(await admin.JsonAsync("/api/admin/funnel?days=41"))["joined"]);
        var refused = await user.GetAsync("/api/admin/funnel", Cancel);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        var bad = await admin.GetAsync("/api/admin/funnel?days=0", Cancel);
        Assert.Equal("bad_days", await bad.ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "ADM-27")]
    public async Task ADM27_the_users_stuck_at_a_step()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, reza) = await ThreeUsersAsync(app);

        var funnel = await admin.JsonAsync("/api/admin/funnel?days=7&step=made");

        var stuck = funnel.GetProperty("stuck").EnumerateArray().ToList();
        Assert.Equal([reza], stuck.Select(u => u.GetProperty("id").GetInt64()));
        Assert.Equal("Reza", stuck[0].GetProperty("name").GetString());
        Assert.Equal(1, stuck[0].GetProperty("bots").GetInt32());
        Assert.Equal(2, Steps(funnel)["made"]);
    }

    [Theory]
    [Trait("Rule", "ADM-27")]
    [InlineData("used")]
    [InlineData("nothing")]
    public async Task ADM27_a_wrong_step_is_refused(string step)
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();

        var response = await admin.GetAsync($"/api/admin/funnel?step={step}", Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_step", await response.ErrorCodeAsync());
    }
}
