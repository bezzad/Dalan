using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Agent;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>SITE-43: the answer that opens a session says when a newer agent is out, and refuses one older than the minimum.</summary>
public sealed class AgentUpdateNoticeTests(PostgresServer postgres) : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("dalan-agent-files").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The server's agent folder after a signed release of <paramref name="version"/> (DEL-11).</summary>
    private async Task<DalanApp> StartAsync(string? version, string minVersion = "")
    {
        if (version is not null)
            await File.WriteAllTextAsync(Path.Combine(_folder, "manifest.json"),
                $$$"""{"version":"{{{version}}}","files":{"dalan-linux-x64":"00"}}""", Cancel);
        return await SitesApp.StartAsync(postgres, ("Sites:AgentFolder", _folder), ("Sites:AgentMinVersion", minVersion));
    }

    private static readonly string[] MySite = ["mysite"];

    private static Task<HttpResponseMessage> OpenAsync(HttpClient agent, string? version) =>
        agent.PostAsJsonAsync("/api/tunnel/sessions", version is null ? (object)new { sites = MySite } : new { sites = MySite, version }, Cancel);

    [Fact]
    [Trait("Rule", "SITE-43")]
    public async Task SITE43_an_older_agent_hears_of_the_newer_version()
    {
        await using var app = await StartAsync("1.120.0", minVersion: "1.100.0");
        var (browser, _, key) = await app.BuilderAsync();
        await browser.BetaAsync(); // ADM-32: a release that is not public yet goes to beta users.
        var agent = app.Agent(key);

        var answer = await (await OpenAsync(agent, "1.110.0")).Content.ReadFromJsonAsync<JsonElement>(Cancel);

        var update = answer.GetProperty("update");
        Assert.Equal("1.120.0", update.GetProperty("version").GetString());
        Assert.Equal("1.100.0", update.GetProperty("min_version").GetString());
        Assert.True(answer.TryGetProperty("session", out _));
    }

    [Theory]
    [Trait("Rule", "SITE-43")]
    [InlineData("1.120.0", "1.120.0")] // the same version
    [InlineData("1.120.0", "1.121.0")] // a newer agent (a beta)
    [InlineData(null, "1.0.0")] // no signed release on the server
    [InlineData("1.120.0", "0.1.0+abc")] // a build of no release: never offered one
    public async Task SITE43_no_notice_when_the_agent_is_not_older(string? server, string agentVersion)
    {
        await using var app = await StartAsync(server);
        var (_, _, key) = await app.BuilderAsync();

        var answer = await (await OpenAsync(app.Agent(key), agentVersion)).Content.ReadFromJsonAsync<JsonElement>(Cancel);

        Assert.False(answer.TryGetProperty("update", out _), answer.ToString());
    }

    [Theory]
    [Trait("Rule", "SITE-43")]
    [InlineData("1.110.0")]
    [InlineData(null)]
    public async Task SITE43_an_agent_older_than_the_minimum_gets_426_and_its_site_stays_offline(string? agentVersion)
    {
        await using var app = await StartAsync("1.130.0", minVersion: "1.120.0");
        var (browser, _, key) = await app.BuilderAsync();

        var response = await OpenAsync(app.Agent(key), agentVersion);

        Assert.Equal(HttpStatusCode.UpgradeRequired, response.StatusCode);
        Assert.Equal("update_required", await response.ErrorCodeAsync());
        Assert.Contains("install.sh", await response.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        var sites = await browser.GetFromJsonAsync<JsonElement>("/api/sites", Cancel);
        Assert.DoesNotContain(sites.GetProperty("sites").EnumerateArray(), s => s.GetProperty("online").GetBoolean());
    }

    [Fact]
    [Trait("Rule", "SITE-43")]
    public void SITE43_versions_compare_by_number()
    {
        Assert.True(AgentVersion.IsOlder("1.9.0", "1.10.0"));
        Assert.True(AgentVersion.IsOlder("1.120.5", "2.0.0"));
        Assert.False(AgentVersion.IsOlder("1.10.0", "1.9.0"));
        Assert.False(AgentVersion.IsOlder("1.10.0", "1.10.0"));
        Assert.Equal("1.250.0", AgentVersion.Of("1.250.0+0b1c2d"));
    }

    [Fact]
    [Trait("Rule", "SITE-43")]
    public async Task SITE43_the_agent_sends_its_version_and_prints_the_notice()
    {
        await using var app = await StartAsync("999.0.0");
        var (browser, _, key) = await app.BuilderAsync();
        await browser.BetaAsync();
        using var printed = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        using var output = TextWriter.Synchronized(printed);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var agent = app.RealAgent(key, FakeLocalApp.Text("hi"), output);
        agent.Version = "1.0.0";
        var run = agent.RunAsync([new("mysite", 3000)], stop.Token);
        await browser.WaitOnlineAsync("mysite");
        // The site is online before the agent reads the answer; a visit it serves comes after its printed lines.
        Assert.Equal("hi", await app.Visitor("mysite").GetStringAsync("/", Cancel));
        await stop.CancelAsync();
        await run;

        Assert.Contains("A new version of the agent is out: 999.0.0", printed.ToString(), StringComparison.Ordinal);
    }
}
