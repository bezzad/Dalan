using Dalan.Agent;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>AGT-25: "dalan start" runs one version from the versions folder and starts it again after a crash. AGT-30: the switch to an update. AGT-27, AGT-28: its notes.</summary>
public sealed class LauncherTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dalan-launcher").FullName;
    private readonly List<(string File, string[] Arguments)> _runs = [];
    private readonly List<TimeSpan> _waits = [];
    private readonly StringWriter _output = new(System.Globalization.CultureInfo.InvariantCulture);

    public void Dispose()
    {
        _output.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [Trait("Rule", "AGT-32")]
    [InlineData("1.100.0", "1.142.1", "1.142.1")]   // an old first copy: the running version counts
    [InlineData("1.142.1", "1.9.0", "1.142.1")]     // numeric, not alphabetical
    [InlineData("1.142.1", "", "1.142.1")]
    [InlineData("1.142.1", "unknown", "1.142.1")]
    public void AGT32_update_compares_with_the_version_that_runs(string own, string named, string expected)
    {
        Directory.CreateDirectory(Versions);
        if (named.Length > 0) Launcher.MakeCurrent(Versions, named);

        Assert.Equal(expected, Launcher.InstalledVersion(Versions, own));
    }

    [Fact]
    [Trait("Rule", "AGT-32")]
    public void AGT32_no_current_file_means_this_file_is_the_version()
    {
        Assert.Equal("1.5.0", Launcher.InstalledVersion(Path.Combine(_root, "none"), "1.5.0"));
    }

    [Fact]
    [Trait("Rule", "AGT-33")]
    public void AGT33_an_old_first_copy_becomes_the_current_version()
    {
        var self = Self("agent 1.116.0");
        Directory.CreateDirectory(Path.Combine(Versions, "2.9.0"));
        File.WriteAllText(Path.Combine(Versions, "2.9.0", "dalan"), "agent 2.9.0");
        Launcher.MakeCurrent(Versions, "2.9.0");

        Assert.True(Launcher.RefreshFile(Versions, self, "1.116.0", _output));

        Assert.Equal("agent 2.9.0", File.ReadAllText(self));
        if (!OperatingSystem.IsWindows())
            Assert.True(File.GetUnixFileMode(self).HasFlag(UnixFileMode.UserExecute));
        Assert.False(File.Exists(self + ".new"));
        Assert.Contains("2.9.0", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Rule", "AGT-33")]
    [InlineData("2.9.0")]
    [InlineData("2.10.0")]
    public void AGT33_a_file_that_is_not_older_is_not_touched(string own)
    {
        var self = Self("agent " + own);
        Directory.CreateDirectory(Path.Combine(Versions, "2.9.0"));
        File.WriteAllText(Path.Combine(Versions, "2.9.0", "dalan"), "agent 2.9.0");
        Launcher.MakeCurrent(Versions, "2.9.0");

        Assert.False(Launcher.RefreshFile(Versions, self, own, _output));
        Assert.Equal("agent " + own, File.ReadAllText(self));
    }

    [Fact]
    [Trait("Rule", "AGT-33")]
    public void AGT33_a_file_in_the_versions_folder_or_a_missing_version_is_not_touched()
    {
        var inside = Path.Combine(Versions, "1.0.0", "dalan");
        Directory.CreateDirectory(Path.GetDirectoryName(inside)!);
        File.WriteAllText(inside, "agent 1.0.0");
        Launcher.MakeCurrent(Versions, "2.9.0");

        Assert.False(Launcher.RefreshFile(Versions, inside, "1.0.0", _output));
        Assert.False(Launcher.RefreshFile(Versions, Self("agent 1.0.0"), "1.0.0", _output)); // no 2.9.0 file
        Assert.Equal("agent 1.0.0", File.ReadAllText(inside));
    }

    [Fact]
    [Trait("Rule", "AGT-33")]
    public async Task AGT33_a_healthy_switch_updates_the_launcher_file_and_a_rollback_does_not()
    {
        await Switching(file =>
        {
            Launcher.MarkHealthy(file);
            return 0;
        }).RunAsync([], Cancel);
        Assert.Equal("agent 1.5.0", await File.ReadAllTextAsync(Path.Combine(_root, "bin", "dalan"), Cancel));

        Directory.Delete(_root, recursive: true);
        Directory.CreateDirectory(_root);
        await Switching(_ => 1, 0).RunAsync([], Cancel);
        Assert.Equal("agent 1.4.0", await File.ReadAllTextAsync(Path.Combine(_root, "bin", "dalan"), Cancel));
    }

    private string Versions => Path.Combine(_root, "versions");

    private string Self(string text = "agent 1.4.0", string name = "dalan")
    {
        var path = Path.Combine(_root, "bin", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>The agent's exit codes, one per run; the clock moves by <paramref name="runFor"/> during each run.</summary>
    private Launcher Make(string self, string version, int[] exits, ManualTime? time = null, TimeSpan[]? runFor = null)
    {
        var clock = time ?? new ManualTime();
        return new Launcher(Versions, self, version, (file, arguments, _) =>
        {
            var index = _runs.Count;
            _runs.Add((file, [.. arguments]));
            clock.Advance(runFor is null ? TimeSpan.FromSeconds(1) : runFor[index]);
            return Task.FromResult(exits[index]);
        }, _output)
        {
            Delay = (wait, _) =>
            {
                _waits.Add(wait);
                return Task.CompletedTask;
            },
            Time = clock,
        };
    }

    [Fact]
    [Trait("Rule", "AGT-25")]
    public async Task AGT25_first_start_copies_itself_into_the_versions_folder_and_runs_that_copy()
    {
        var self = Self();

        Assert.Equal(0, await Make(self, "1.4.0", [0]).RunAsync(["--config", "/c/dalan.json"], Cancel));

        var copy = Path.Combine(Versions, "1.4.0", "dalan");
        Assert.Equal("agent 1.4.0", await File.ReadAllTextAsync(copy, Cancel));
        Assert.Equal("1.4.0", (await File.ReadAllTextAsync(Path.Combine(Versions, "current"), Cancel)).Trim());
        Assert.Equal([(copy, ["run", "--config", "/c/dalan.json"])], _runs.Select(run => (run.File, run.Arguments)).ToArray(),
            new RunComparer());
        if (!OperatingSystem.IsWindows())
            Assert.True(File.GetUnixFileMode(copy).HasFlag(UnixFileMode.UserExecute));
        Assert.Empty(Directory.GetFiles(Versions, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    [Trait("Rule", "AGT-25")]
    public async Task AGT25_a_newer_install_becomes_current_and_a_known_version_is_kept()
    {
        await Make(Self("agent 1.4.0"), "1.4.0", [0]).RunAsync([], Cancel);
        await File.WriteAllTextAsync(Path.Combine(Versions, "current"), "1.5.0", Cancel);
        Directory.CreateDirectory(Path.Combine(Versions, "1.5.0"));
        await File.WriteAllTextAsync(Path.Combine(Versions, "1.5.0", "dalan"), "agent 1.5.0", Cancel);

        // The same launcher again: 1.4.0 is known, so the current 1.5.0 (an update) runs.
        await Make(Self("agent 1.4.0"), "1.4.0", [0, 0]).RunAsync([], Cancel);
        // A new file on the PATH (install.sh again): its version is new, so it becomes current.
        await Make(Self("agent 1.6.0"), "1.6.0", [0, 0, 0]).RunAsync([], Cancel);

        Assert.Equal(Path.Combine(Versions, "1.5.0", "dalan"), _runs[1].File);
        Assert.Equal(Path.Combine(Versions, "1.6.0", "dalan"), _runs[2].File);
        Assert.Equal("1.6.0", (await File.ReadAllTextAsync(Path.Combine(Versions, "current"), Cancel)).Trim());
    }

    [Fact]
    [Trait("Rule", "AGT-25")]
    public async Task AGT25_a_crash_on_windows_starts_the_agent_again_after_1_then_2_then_4_seconds()
    {
        var self = Self(name: "dalan.exe");

        Assert.Equal(0, await Make(self, "1.4.0", [-1073741819, 1, 255, 0]).RunAsync([], Cancel));

        Assert.Equal(4, _runs.Count);
        Assert.All(_runs, run => Assert.Equal(Path.Combine(Versions, "1.4.0", "dalan.exe"), run.File));
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)], _waits);
        Assert.Contains("Starting it again in 1 s", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-25")]
    public async Task AGT25_the_wait_stops_at_30_seconds_and_a_long_run_resets_it()
    {
        var exits = Enumerable.Repeat(1, 8).Append(0).ToArray();
        var runFor = Enumerable.Repeat(TimeSpan.FromSeconds(1), 7).Append(TimeSpan.FromMinutes(5)).Append(TimeSpan.FromSeconds(1)).ToArray();

        await Make(Self(), "1.4.0", exits, runFor: runFor).RunAsync([], Cancel);

        int[] seconds = [1, 2, 4, 8, 16, 30, 30, 1];
        Assert.Equal(seconds.Select(s => TimeSpan.FromSeconds(s)), _waits);
    }

    [Fact]
    [Trait("Rule", "AGT-25")]
    public async Task AGT25_a_stop_ends_the_launcher_without_starting_the_agent_again()
    {
        using var stop = new CancellationTokenSource();
        var launcher = new Launcher(Versions, Self(), "1.4.0", async (_, _, token) =>
        {
            _runs.Add(("", []));
            await stop.CancelAsync(); // Ctrl+C or SIGTERM while the agent runs: the runner stops it and gives its code.
            return token.IsCancellationRequested ? 143 : 0;
        }, _output);

        Assert.Equal(0, await launcher.RunAsync([], stop.Token));
        Assert.Single(_runs);
    }

    [Fact]
    [Trait("Rule", "AGT-25")]
    public void AGT25_run_is_the_agent_and_start_is_the_launcher()
    {
        Assert.Equal(CommandKind.Run, CommandLine.Parse(["run"]).Kind);
        Assert.Equal("/c/dalan.json", CommandLine.Parse(["run", "--config", "/c/dalan.json"]).Config);
        Assert.Equal(CommandKind.Start, CommandLine.Parse(["start"]).Kind);
        Assert.Contains("dalan run", CommandLine.Help, StringComparison.Ordinal);
    }

    /// <summary>AGT-30: version 1.4.0 downloads 1.5.0 and asks for the switch (AGT-26); <paramref name="second"/> is the run of 1.5.0.</summary>
    private Launcher Switching(Func<string, int> second, params int[] more)
    {
        var index = 0;
        return new Launcher(Versions, Self(), "1.4.0", (file, arguments, _) =>
        {
            _runs.Add((file, [.. arguments]));
            var run = index++;
            if (run == 0)
            {
                Directory.CreateDirectory(Path.Combine(Versions, "1.5.0"));
                File.WriteAllText(Path.Combine(Versions, "1.5.0", "dalan"), "agent 1.5.0");
                Launcher.WritePending(Versions, "1.5.0", TimeSpan.FromSeconds(60));
                return Task.FromResult(Launcher.UpdateExitCode);
            }

            return Task.FromResult(run == 1 ? second(file) : more[run - 2]);
        }, _output)
        {
            Delay = (wait, _) =>
            {
                _waits.Add(wait);
                return Task.CompletedTask;
            },
        };
    }

    [Fact]
    [Trait("Rule", "AGT-30")]
    public async Task AGT30_the_launcher_switches_to_the_new_version_and_keeps_it_when_its_tunnel_opens()
    {
        var launcher = Switching(file =>
        {
            Launcher.MarkHealthy(file); // "dalan run" does this when its tunnel opens.
            return 0;
        });

        Assert.Equal(0, await launcher.RunAsync([], Cancel));

        Assert.Equal([Path.Combine(Versions, "1.4.0", "dalan"), Path.Combine(Versions, "1.5.0", "dalan")], _runs.Select(run => run.File));
        Assert.Equal("1.5.0", (await File.ReadAllTextAsync(Path.Combine(Versions, "current"), Cancel)).Trim());
        Assert.Null(Launcher.ReadPending(Versions));
        Assert.Equal([TimeSpan.FromSeconds(60)], _waits);
        Assert.DoesNotContain("Going back", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-30")]
    public async Task AGT30_a_new_version_that_fails_is_replaced_by_the_one_before()
    {
        var launcher = Switching(_ => 1, 0);

        Assert.Equal(0, await launcher.RunAsync([], Cancel));

        Assert.Equal(["1.4.0", "1.5.0", "1.4.0"], _runs.Select(run => Path.GetFileName(Path.GetDirectoryName(run.File))));
        Assert.Equal("1.4.0", (await File.ReadAllTextAsync(Path.Combine(Versions, "current"), Cancel)).Trim());
        Assert.Contains("Going back to 1.4.0", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-28")]
    public async Task AGT28_the_launcher_leaves_a_trial_for_the_new_version_and_a_rollback_note()
    {
        await Switching(_ => 1, 0).RunAsync([], Cancel);

        var note = Assert.Single(UpdateReports.Read(Versions));
        Assert.Equal(("rollback", "1.4.0", "1.5.0"), (note.Result, note.FromVersion, note.AgentVersion));
        Assert.False(File.Exists(Path.Combine(Versions, "trial")));
    }

    [Fact]
    [Trait("Rule", "AGT-27")]
    public async Task AGT27_a_download_that_is_gone_keeps_the_old_version_and_warns()
    {
        var index = 0;
        var launcher = new Launcher(Versions, Self(), "1.4.0", (file, arguments, _) =>
        {
            _runs.Add((file, [.. arguments]));
            if (index++ > 0) return Task.FromResult(0);
            Launcher.WritePending(Versions, "1.5.0", TimeSpan.FromSeconds(60)); // the file was checked, then an antivirus took it
            return Task.FromResult(Launcher.UpdateExitCode);
        }, _output) { Delay = (_, _) => Task.CompletedTask };

        await launcher.RunAsync([], Cancel);

        Assert.All(_runs, run => Assert.Equal(Path.Combine(Versions, "1.4.0", "dalan"), run.File));
        Assert.Equal("blocked", Assert.Single(UpdateReports.Read(Versions)).Result);
        Assert.Contains("antivirus", UpdateReports.BlockedWarning(Versions), StringComparison.Ordinal);
    }

    private sealed class RunComparer : IEqualityComparer<(string File, string[] Arguments)>
    {
        public bool Equals((string File, string[] Arguments) x, (string File, string[] Arguments) y) =>
            x.File == y.File && x.Arguments.SequenceEqual(y.Arguments);

        public int GetHashCode((string File, string[] Arguments) run) => run.File.GetHashCode(StringComparison.Ordinal);
    }

    private sealed class ManualTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
