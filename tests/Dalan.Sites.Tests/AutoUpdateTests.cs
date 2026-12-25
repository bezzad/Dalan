using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dalan.Agent;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>AGT-26, AGT-28 and SITE-44: under the launcher the agent downloads a signed release from its Dalan server and switches when idle.</summary>
public sealed class AutoUpdateTests(PostgresServer postgres) : IDisposable
{
    private const string File = "dalan-linux-x64";
    private readonly string _server = Directory.CreateTempSubdirectory("dalan-agent-files").FullName;
    private readonly string _versions = Directory.CreateTempSubdirectory("dalan-versions").FullName;
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly StringWriter _printed = new(System.Globalization.CultureInfo.InvariantCulture);

    public void Dispose()
    {
        _key.Dispose();
        _printed.Dispose();
        Directory.Delete(_server, recursive: true);
        Directory.Delete(_versions, recursive: true);
    }

    private string PublicKey => _key.ExportSubjectPublicKeyInfoPem();

    /// <summary>A release on the server, as the release run writes it (DEL-11), signed with a test key.</summary>
    private async Task ReleaseAsync(string version, string content, string? hashOf = null, ECDsa? signer = null)
    {
        await System.IO.File.WriteAllTextAsync(Path.Combine(_server, File), content, Cancel);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(hashOf ?? content)));
        var manifest = Encoding.UTF8.GetBytes($$$"""{"version":"{{{version}}}","files":{"{{{File}}}":"{{{hash}}}"}}""");
        await System.IO.File.WriteAllBytesAsync(Path.Combine(_server, "manifest.json"), manifest, Cancel);
        var signature = (signer ?? _key).SignData(manifest, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        await System.IO.File.WriteAllBytesAsync(Path.Combine(_server, "manifest.sig"), signature, Cancel);
    }

    private Task<DalanApp> StartAsync(string idleSeconds = "0") => SitesApp.StartAsync(postgres, ("Sites:AgentFolder", _server),
        ("Sites:AgentUpdateIdleSeconds", idleSeconds), ("Sites:AgentUpdateHealthSeconds", "45"));

    private Updater Updater(DalanApp app) => new(app.CreateClient(), _versions, "dalan", _printed) { PublicKey = PublicKey, FileName = File };

    private string Installed(string version) => Path.Combine(_versions, version, "dalan");

    [Fact]
    [Trait("Rule", "SITE-44")]
    public async Task SITE44_the_server_serves_the_manifest_and_tells_how_to_update()
    {
        await ReleaseAsync("1.120.0", "agent 1.120.0");
        await using var app = await StartAsync(idleSeconds: "90");
        var (browser, _, key) = await app.BuilderAsync();
        await browser.BetaAsync();
        string[] sites = ["mysite"];

        var answer = await (await app.Agent(key).PostAsJsonAsync("/api/tunnel/sessions", new { sites, version = "1.110.0" }, Cancel))
            .Content.ReadFromJsonAsync<JsonElement>(Cancel);

        var update = answer.GetProperty("update");
        Assert.Equal(90, update.GetProperty("idle_seconds").GetInt32());
        Assert.Equal(45, update.GetProperty("health_seconds").GetInt32());
        using var visitor = app.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/downloads/manifest.json", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/downloads/manifest.sig", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "AGT-26")]
    public async Task AGT26_a_signed_release_is_downloaded_and_checked()
    {
        await ReleaseAsync("1.120.0", "agent 1.120.0");
        await using var app = await StartAsync();

        Assert.Equal("1.120.0", await Updater(app).DownloadAsync("1.110.0", Cancel));

        Assert.Equal("agent 1.120.0", await System.IO.File.ReadAllTextAsync(Installed("1.120.0"), Cancel));
        Assert.Contains("Checked the signature", _printed.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-26")]
    public async Task AGT26_a_wrong_signature_is_never_kept()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await ReleaseAsync("1.120.0", "agent 1.120.0", signer: other);
        await using var app = await StartAsync();

        Assert.Null(await Updater(app).DownloadAsync("1.110.0", Cancel));

        Assert.False(Directory.Exists(Path.Combine(_versions, "1.120.0")));
        Assert.Contains("signature", _printed.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-26")]
    public async Task AGT26_a_file_that_does_not_match_the_manifest_is_deleted()
    {
        await ReleaseAsync("1.120.0", "a changed file", hashOf: "agent 1.120.0");
        await using var app = await StartAsync();

        Assert.Null(await Updater(app).DownloadAsync("1.110.0", Cancel));

        Assert.Empty(Directory.EnumerateFiles(_versions, "*", SearchOption.AllDirectories));
    }

    [Fact]
    [Trait("Rule", "AGT-26")]
    public async Task AGT26_no_download_when_this_version_is_the_newest()
    {
        await ReleaseAsync("1.120.0", "agent 1.120.0");
        await using var app = await StartAsync();

        Assert.Null(await Updater(app).DownloadAsync("1.120.0", Cancel));

        Assert.False(Directory.Exists(Path.Combine(_versions, "1.120.0")));
    }

    [Theory]
    [Trait("Rule", "AGT-32")]
    [InlineData("1.142.1", "1.142.1", false)]   // equal: nothing to download
    [InlineData("1.9.0", "1.10.0", true)]       // numeric, not alphabetical: 10 is newer than 9
    [InlineData("1.10.0", "1.9.0", false)]      // the server's file is older: never go back
    [InlineData("1.142.1+abc", "1.142.1", false)]
    public async Task AGT32_only_a_larger_version_is_downloaded(string current, string released, bool downloads)
    {
        await ReleaseAsync(released, "agent " + released);
        await using var app = await StartAsync();

        var result = await Updater(app).DownloadAsync(current, Cancel);

        Assert.Equal(downloads ? released : null, result);
        Assert.Equal(downloads, Directory.Exists(Path.Combine(_versions, released)));
        if (!downloads) Assert.Contains("Already up to date", _printed.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-26")]
    public async Task AGT26_the_agent_switches_only_after_no_request_for_idle_seconds()
    {
        await ReleaseAsync("1.120.0", "agent 1.120.0");
        await using var app = await StartAsync();
        var time = new FakeTime();
        var last = time.GetUtcNow();
        var waits = new List<TimeSpan>();
        var restarted = false;
        var auto = new AutoUpdate(Updater(app), _versions, "1.110.0", () => last, () => restarted = true, _printed)
        {
            Time = time,
            Delay = (wait, _) =>
            {
                waits.Add(wait);
                time.Advance(wait);
                return Task.CompletedTask;
            },
        };

        await auto.OnUpdateAsync(new AgentUpdate("1.120.0", null, 120, 45), Cancel);

        Assert.Equal([TimeSpan.FromSeconds(120)], waits);
        Assert.True(restarted && auto.Ready);
        Assert.Equal(("1.120.0", TimeSpan.FromSeconds(45)), Launcher.ReadPending(_versions));
    }

    [Fact]
    [Trait("Rule", "AGT-26")]
    public async Task AGT26_the_running_agent_downloads_and_stops_for_the_launcher()
    {
        await ReleaseAsync("1.120.0", "agent 1.120.0");
        await using var app = await StartAsync();
        var (browser, _, key) = await app.BuilderAsync();
        await browser.BetaAsync();
        using var output = TextWriter.Synchronized(_printed);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var agent = app.RealAgent(key, FakeLocalApp.Text("hi"), output);
        agent.Version = "1.110.0";
        var auto = new AutoUpdate(Updater(app), _versions, agent.Version, () => agent.LastRequestAt, stop.Cancel, output);
        agent.OnUpdate = update => auto.OnUpdateAsync(update, stop.Token);

        await agent.RunAsync([new("mysite", 3000)], stop.Token);

        Assert.True(auto.Ready, _printed.ToString());
        Assert.Equal("1.120.0", Launcher.ReadPending(_versions)?.Version);
        Assert.Equal(Launcher.UpdateExitCode, 75);
    }

    [Fact]
    [Trait("Rule", "AGT-26")]
    public void AGT26_dalan_update_is_a_command()
    {
        Assert.Equal(CommandKind.Update, CommandLine.Parse(["update"]).Kind);
        Assert.Contains("dalan update", CommandLine.Help, StringComparison.Ordinal);
        Assert.Equal("dalan-linux-x64", Dalan.Agent.Updater.FileFor("linux", System.Runtime.InteropServices.Architecture.X64));
        Assert.Equal("dalan-windows-arm64.exe", Dalan.Agent.Updater.FileFor("windows", System.Runtime.InteropServices.Architecture.Arm64));
        Assert.Equal("dalan-macos-arm64", Dalan.Agent.Updater.FileFor("macos", System.Runtime.InteropServices.Architecture.Arm64));
    }

    private static async Task<JsonElement[]> UpdatesAsync(DalanApp app) =>
        [.. (await (await app.AdminAsync()).GetFromJsonAsync<JsonElement>("/api/admin/agent-updates", Cancel)).GetProperty("versions").EnumerateArray()];

    [Fact]
    [Trait("Rule", "AGT-28")]
    public async Task AGT28_a_bad_download_posts_a_failure()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await ReleaseAsync("1.120.0", "agent 1.120.0", signer: other);
        await using var app = await StartAsync();
        var (_, _, key) = await app.BuilderAsync();
        using var http = app.CreateClient();
        var auto = new AutoUpdate(Updater(app), _versions, "1.110.0", () => default, () => { }, _printed)
        {
            Report = report => UpdateReports.PostAsync(http, key, report, Cancel),
        };

        await auto.OnUpdateAsync(new AgentUpdate("1.120.0", null, 0, 45), Cancel);

        var row = Assert.Single(await UpdatesAsync(app));
        Assert.Equal(("1.120.0", 1, 0), (row.GetProperty("version").GetString(), row.GetProperty("tries").GetInt32(), row.GetProperty("successes").GetInt32()));
        Assert.False(auto.Ready);
    }

    [Fact]
    [Trait("Rule", "AGT-28")]
    public async Task AGT28_the_new_version_reports_its_success_and_the_notes_with_six_fields_only()
    {
        await using var app = await StartAsync();
        var (_, _, key) = await app.BuilderAsync();
        using var http = app.CreateClient();
        UpdateReports.Add(_versions, "blocked", "1.100.0", "1.110.0");
        UpdateReports.StartTrial(_versions, "1.110.0", "1.120.0");

        await UpdateReports.SendAsync(http, key, _versions, "1.120.0", Cancel);

        var rows = await UpdatesAsync(app);
        Assert.Equal(["1.120.0 1/1", "1.110.0 1/0"], rows.Select(r =>
            $"{r.GetProperty("version").GetString()} {r.GetProperty("tries").GetInt32()}/{r.GetProperty("successes").GetInt32()}"));
        Assert.Empty(UpdateReports.Read(_versions));
        var body = JsonSerializer.Serialize(UpdateReports.Json("success", "1.110.0", "1.120.0"), AgentJson.Default.UpdateReportJson);
        Assert.Equal(["agent_version", "arch", "channel", "from_version", "os", "result"],
            JsonElement.Parse(body).EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Rule", "ADM-32")]
    public async Task ADM32_the_agent_reports_with_the_channel_the_server_named()
    {
        await using var app = await StartAsync();
        var (browser, _, key) = await app.BuilderAsync();
        await browser.BetaAsync();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var agent = app.RealAgent(key, FakeLocalApp.Text("hi"), TextWriter.Null);
        agent.OnOnline = session =>
        {
            UpdateReports.SetChannel(_versions, session.Channel);
            stop.Cancel();
        };
        await agent.RunAsync([new("mysite", 3000)], stop.Token);
        UpdateReports.Add(_versions, "rollback", "1.110.0", "1.120.0");

        using var http = app.CreateClient();
        await UpdateReports.SendAsync(http, key, _versions, "1.110.0", Cancel);

        Assert.Equal("beta", Assert.Single(await UpdatesAsync(app)).GetProperty("channel").GetString());
    }

    private sealed class FakeTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    /// <summary>CON-53: the console's Check for update: each step it reports, the exit code it asks for, the step it ends with.</summary>
    private async Task<(Dalan.WebConsole.UpdateStep End, List<Dalan.WebConsole.UpdateStep> Steps, int? Exit)> ConsoleUpdateAsync(DalanApp app, string running)
    {
        var steps = new List<Dalan.WebConsole.UpdateStep>();
        int? exit = null;
        var end = await ConsoleUpdate.RunAsync(Updater(app), _versions, running, steps.Add, code => exit = code, Cancel);
        return (end, steps, exit);
    }

    [Fact]
    [Trait("Rule", "CON-53")]
    public async Task CON53_check_for_update_downloads_shows_each_step_and_switches_through_the_launcher()
    {
        await ReleaseAsync("2.6.0", "agent 2.6.0");
        await using var app = await StartAsync();

        var (end, steps, exit) = await ConsoleUpdateAsync(app, "2.5.0");

        Assert.Equal(new Dalan.WebConsole.UpdateStep("ready", "2.5.0", "2.6.0"), end);
        Assert.Equal(Launcher.UpdateExitCode, exit);
        Assert.Equal("2.6.0", Launcher.ReadPending(_versions)?.Version);
        Assert.Equal(["checking", "downloading", "verifying"], steps.Select(s => s.State).Distinct());
        Assert.Contains(steps, s => s is { State: "downloading", To: "2.6.0", Percent: 100 });
        Assert.Equal("agent 2.6.0", await System.IO.File.ReadAllTextAsync(Installed("2.6.0"), Cancel));
    }

    [Fact]
    [Trait("Rule", "CON-53")]
    public async Task CON53_a_newer_version_already_downloaded_only_restarts()
    {
        await ReleaseAsync("2.6.0", "agent 2.6.0");
        await using var app = await StartAsync();
        Launcher.MakeCurrent(_versions, "2.6.0");   // an earlier "dalan update" made it current; 2.5.0 still runs

        var (end, _, exit) = await ConsoleUpdateAsync(app, "2.5.0");

        Assert.Equal(new Dalan.WebConsole.UpdateStep("ready", "2.5.0", "2.6.0"), end);
        Assert.Equal(ConsoleUpdate.RestartCode, exit);
        Assert.False(Directory.Exists(Path.Combine(_versions, "2.6.0")));   // nothing downloaded again (AGT-32)
        Assert.Null(Launcher.ReadPending(_versions));
    }

    [Fact]
    [Trait("Rule", "CON-53")]
    public async Task CON53_up_to_date_neither_downloads_nor_restarts()
    {
        await ReleaseAsync("2.6.0", "agent 2.6.0");
        await using var app = await StartAsync();

        var (end, _, exit) = await ConsoleUpdateAsync(app, "2.6.0");

        Assert.Equal(new Dalan.WebConsole.UpdateStep("current", "2.6.0", "2.6.0"), end);
        Assert.Null(exit);
    }

    [Fact]
    [Trait("Rule", "CON-53")]
    public async Task CON53_a_wrong_signature_fails_with_its_reason_and_never_restarts()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await ReleaseAsync("2.6.0", "agent 2.6.0", signer: other);
        await using var app = await StartAsync();

        var (end, _, exit) = await ConsoleUpdateAsync(app, "2.5.0");

        Assert.Equal("failed", end.State);
        Assert.Contains("signature", end.Error, StringComparison.Ordinal);
        Assert.Null(exit);
        Assert.False(Directory.Exists(Path.Combine(_versions, "2.6.0")));
    }

    [Fact]
    [Trait("Rule", "CON-67")]
    public async Task CON67_the_server_offered_update_waits_while_the_console_is_in_use()
    {
        await ReleaseAsync("1.120.0", "agent 1.120.0");
        await using var app = await StartAsync();
        var time = new FakeTime();
        var last = time.GetUtcNow();
        var waits = new List<TimeSpan>();
        var asked = 0;
        var restarted = false;
        var auto = new AutoUpdate(Updater(app), _versions, "1.110.0", () => last, () => restarted = true, _printed)
        {
            Time = time,
            Delay = (wait, _) =>
            {
                waits.Add(wait);
                time.Advance(wait);
                return Task.CompletedTask;
            },
            MayRestart = () => Task.FromResult(++asked > 2),   // Claude works, then the owner types, then all is idle
        };

        await auto.OnUpdateAsync(new AgentUpdate("1.120.0", null, 120, 45), Cancel);

        Assert.Equal([TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30)], waits);
        Assert.True(restarted && auto.Ready);
    }

    [Theory]
    [Trait("Rule", "CON-67")]
    [InlineData(false, 900, new string[0], true)]
    [InlineData(false, 900, new[] { "idle", "stopped" }, true)]
    [InlineData(false, 60, new string[0], false)]                  // the owner typed a minute ago
    [InlineData(true, 900, new string[0], false)]                  // a chat's Claude answers or waits for the owner
    [InlineData(false, 900, new[] { "idle", "busy" }, false)]      // a Claude session on the PC works
    [InlineData(false, 900, new[] { "waiting" }, false)]
    public void CON67_the_console_is_idle_only_when_nothing_works_and_nobody_uses_it(bool chat, int sinceUse, string[] pc, bool idle)
    {
        var why = Dalan.WebConsole.Idle.Why(chat, false, TimeSpan.FromSeconds(sinceUse), TimeSpan.FromSeconds(600), () => pc);
        Assert.Equal(idle, why.Length == 0);
    }

    [Fact]
    [Trait("Rule", "CON-134")]
    public void CON134_a_main_session_that_waits_for_its_working_thread_is_not_idle()
    {
        var why = Dalan.WebConsole.Idle.Why(false, true, TimeSpan.FromSeconds(900), TimeSpan.FromSeconds(600), () => []);
        Assert.Contains("thread", why, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Rule", "CON-135")]
    [InlineData(false, false, 0, 100, 2000, true)]      // nobody watches, its last turn was long ago
    [InlineData(false, false, 0, 1500, 2000, false)]    // a thread done 500 s ago: still open, the compactor's warm minutes
    [InlineData(true, false, 0, 0, 2000, false)]        // a page watches it
    [InlineData(false, true, 0, 0, 2000, false)]        // it answers or waits for the owner
    [InlineData(false, false, 1900, 0, 2000, false)]    // the page left a moment ago
    public void CON135_an_unwatched_chat_closes_only_long_after_its_last_turn(bool watched, bool working, double seen, double lastTurn, double now, bool close) =>
        Assert.Equal(close, Dalan.WebConsole.Idle.Unused(watched, working, seen, lastTurn, now, 1800));
}
