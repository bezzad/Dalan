using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>ADM-30 and ADM-31: the agents' update reports, their rate per version in the admin overview, and the halt.</summary>
public sealed class AgentReportsTests(PostgresServer postgres) : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("dalan-agent-files").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<DalanApp> StartAsync(string? release = null)
    {
        if (release is not null)
            await File.WriteAllTextAsync(Path.Combine(_folder, "manifest.json"),
                $$$"""{"version":"{{{release}}}","files":{"dalan-linux-x64":"00"}}""", Cancel);
        return await SitesApp.StartAsync(postgres, ("Sites:AgentFolder", _folder), ("Sites:AgentHaltMinReports", "20"),
            ("Sites:AgentHaltFailurePercent", "5"));
    }

    private static object Report(string result, string version = "1.130.0", string channel = "stable") =>
        new { agent_version = version, from_version = "1.120.0", os = "linux", arch = "x64", channel, result };

    private static async Task PostAsync(HttpClient agent, string result, int times = 1)
    {
        for (var i = 0; i < times; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await agent.PostAsJsonAsync("/api/agent/reports", Report(result), Cancel)).StatusCode);
    }

    private static async Task<JsonElement[]> UpdatesAsync(HttpClient admin) =>
        [.. (await admin.GetFromJsonAsync<JsonElement>("/api/admin/agent-updates", Cancel)).GetProperty("versions").EnumerateArray()];

    private static async Task<bool> OfferedAsync(HttpClient agent)
    {
        string[] sites = ["mysite"];
        var answer = await (await agent.PostAsJsonAsync("/api/tunnel/sessions", new { sites, version = "1.120.0" }, Cancel))
            .Content.ReadFromJsonAsync<JsonElement>(Cancel);
        return answer.TryGetProperty("update", out _);
    }

    [Fact]
    [Trait("Rule", "ADM-30")]
    public async Task ADM30_the_overview_shows_tries_and_the_failure_rate_per_version_and_channel()
    {
        await using var app = await StartAsync();
        var (_, _, key) = await app.BuilderAsync();
        var agent = app.Agent(key);

        await PostAsync(agent, "success", 18);
        await PostAsync(agent, "rollback", 2);

        var row = Assert.Single(await UpdatesAsync(await app.AdminAsync()));
        Assert.Equal("1.130.0", row.GetProperty("version").GetString());
        Assert.Equal("stable", row.GetProperty("channel").GetString());
        Assert.Equal(20, row.GetProperty("tries").GetInt32());
        Assert.Equal(18, row.GetProperty("successes").GetInt32());
        Assert.Equal(10, row.GetProperty("failure_percent").GetInt32());
    }

    [Fact]
    [Trait("Rule", "ADM-30")]
    public async Task ADM30_only_the_six_fields_are_kept()
    {
        await using var app = await StartAsync();
        var (_, _, key) = await app.BuilderAsync();

        var sent = await app.Agent(key).PostAsJsonAsync("/api/agent/reports",
            new { agent_version = "1.130.0", from_version = "1.120.0", os = "linux", arch = "x64", channel = "stable", result = "success", pc = "home-pc", path = "/home/ali" },
            Cancel);

        Assert.Equal(HttpStatusCode.NoContent, sent.StatusCode);
        var columns = await PostgresServer.ScalarAsync<string>(app.ConnectionString,
            "SELECT string_agg(column_name, ',' ORDER BY column_name) FROM information_schema.columns WHERE table_schema = 'sites' AND table_name = 'agent_reports'");
        Assert.Equal("agent_version,arch,channel,created_at,from_version,id,os,result", columns);
    }

    [Theory]
    [Trait("Rule", "ADM-30")]
    [InlineData("1.130", "linux", "success")]
    [InlineData("1.130.0", "plan9", "success")]
    [InlineData("1.130.0", "linux", "maybe")]
    public async Task ADM30_a_bad_report_is_refused(string version, string os, string result)
    {
        await using var app = await StartAsync();
        var (_, _, key) = await app.BuilderAsync();

        var sent = await app.Agent(key).PostAsJsonAsync("/api/agent/reports",
            new { agent_version = version, from_version = "1.120.0", os, arch = "x64", channel = "stable", result }, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, sent.StatusCode);
        Assert.Equal("bad_report", await sent.ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "ADM-30")]
    public async Task ADM30_a_blocked_update_tells_the_owner()
    {
        await using var app = await StartAsync();
        var (browser, _, key) = await app.BuilderAsync();

        await PostAsync(app.Agent(key), "blocked");

        var notices = (await browser.GetFromJsonAsync<JsonElement>("/api/inbox", Cancel)).GetProperty("notices").EnumerateArray();
        Assert.Contains(notices, notice => notice.GetProperty("text").GetString()!.Contains("antivirus", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Rule", "ADM-31")]
    public async Task ADM31_a_bad_rate_stops_the_rollout_until_an_admin_starts_it_again()
    {
        await using var app = await StartAsync(release: "1.130.0");
        var (browser, _, key) = await app.BuilderAsync();
        await browser.BetaAsync();
        var agent = app.Agent(key);
        var admin = await app.AdminAsync();

        await PostAsync(agent, "success", 18);
        await PostAsync(agent, "failure", 1);
        Assert.True(await OfferedAsync(agent)); // 19 reports: too few to judge.
        await PostAsync(agent, "rollback", 1);

        Assert.False(await OfferedAsync(agent));
        Assert.True(Assert.Single(await UpdatesAsync(admin)).GetProperty("halted").GetBoolean());
        var notices = (await admin.GetFromJsonAsync<JsonElement>("/api/inbox", Cancel)).GetProperty("notices").EnumerateArray();
        Assert.Contains(notices, notice => notice.GetProperty("title").GetString()!.Contains("1.130.0", StringComparison.Ordinal));

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync("/api/admin/agent-updates/1.130.0/resume", null, Cancel)).StatusCode);
        Assert.True(await OfferedAsync(agent));
    }
}
