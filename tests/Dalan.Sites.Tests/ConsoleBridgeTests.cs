using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Dalan.Agent;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>AGT-43 to AGT-45: which console runs, when it changes and the way back. The two consoles are small shell scripts that write
/// down when they start and end; the real ones meet in tests/contract/bridge.sh.</summary>
public sealed class ConsoleBridgeTests : IDisposable
{
    private const string Version = "2.240.0";
    private readonly string _folder = Directory.CreateTempSubdirectory("dalan-bridge-").FullName;
    private readonly StringWriter _outputText = new();
    private readonly TextWriter _output;
    private readonly FakeTime _time = new();
    private readonly ConcurrentQueue<string> _asked = [];
    private Func<string, Task<string?>> _fetch = _ => Task.FromResult<string?>(null);
    private Action _backup = () => { };
    private volatile bool _on = true;
    private int _slim;

    public ConsoleBridgeTests() => _output = TextWriter.Synchronized(_outputText);

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        _output.Dispose();
    }

    private sealed class FakeTime : TimeProvider
    {
        private long _ticks = new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero).UtcTicks;

        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);

        public void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);
    }

    private string Output { get { lock (_output) return _outputText.ToString(); } }

    private string Versions => Path.Combine(_folder, "console-versions");

    private string NotesFolder => Path.Combine(_folder, "console-bridge");

    private BridgeNotes Notes => new(NotesFolder) { Time = _time };

    /// <summary>What happened, in order: +inside, -inside, copy, +outside, ... and "two" when two consoles ran at once.</summary>
    private string Log => File.Exists(Path.Combine(_folder, "log")) ? string.Join(' ', File.ReadAllLines(Path.Combine(_folder, "log"))) : "";

    private const string Ready = """echo '{"v":1,"event":"ready","port":4321,"version":"9.9.9"}'""";

    private const string Serve = Ready + """
        ; while read -r a; do if [ -e "$D/busy" ]; then b=true; else b=false; fi; echo '{"v":1,"event":"busy","busy":'$b'}'; done
        """;

    private void Install(string version = Version)
    {
        var file = ConsoleReleases.FileOf(Versions, version);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "");
        Launcher.MakeCurrent(Versions, version);
    }

    private ConsoleBridge Bridge(string outside = Serve, bool site = true)
    {
        ConsoleProgram Start(string? path)
        {
            var name = path is null ? "inside" : "outside";
            var script = $$"""
                D='{{_folder}}'; mkdir "$D/one" 2> /dev/null || echo two >> "$D/log"
                echo +{{name}} >> "$D/log"; trap 'echo -{{name}} >> "$D/log"; rmdir "$D/one"' EXIT
                read -r h; echo "$h" >> "$D/hellos"
                {{(path is null ? Serve : outside)}}
                """;
            return new ConsoleProgram("/bin/sh", ["-c", script, "console"], new(1, 1, 2, 5), _output, _output)
            {
                Delay = (_, _) => Task.CompletedTask,
                Trial = path is null ? null : new(2, 3),
            };
        }

        return new ConsoleBridge(site ? Start : null, () => _on, Notes, new OutsideOptions(), Versions, _output)
        {
            Fetch = (than, _) =>
            {
                _asked.Enqueue(than);
                return _fetch(than);
            },
            Slim = _ =>
            {
                Interlocked.Increment(ref _slim);
                return Task.CompletedTask;
            },
            Backup = () =>
            {
                File.AppendAllText(Path.Combine(_folder, "log"), "copy\n");
                _backup();
            },
            Dalan = "2.229.0+abc",
            Time = _time,
            Delay = (_, stop) => Task.Delay(20, stop),
        };
    }

    /// <summary>Runs the bridge while <paramref name="test"/> looks, then stops it as <c>dalan</c> does.</summary>
    private static async Task RunAsync(ConsoleBridge bridge, Func<Task> test)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = bridge.RunAsync(Task.FromResult("mypc.dalans.ir"), stop.Token);
        await test();
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(20), Cancel);
        Assert.Null(bridge.Open);
    }

    private async Task UntilAsync(Func<bool> done)
    {
        for (var i = 0; i < 1000 && !done(); i++) await Task.Delay(10, Cancel);
        Assert.True(done(), $"log: {Log}; output: {Output}");
    }

    [Fact]
    [Trait("Rule", "AGT-45")]
    public async Task AGT45_off_it_asks_nobody_writes_nothing_and_the_inside_console_runs()
    {
        _on = false;
        Install(); // also when one is there
        var bridge = Bridge();

        await RunAsync(bridge, async () =>
        {
            await UntilAsync(() => bridge.Open is not null);
            await Task.Delay(300, Cancel);
            Assert.False(bridge.Outgrown);
        });

        Assert.Equal("+inside -inside", Log);
        Assert.Empty(_asked);
        Assert.Equal(0, _slim);
        Assert.False(Directory.Exists(NotesFolder));
        Assert.Equal("", Output);
    }

    [Fact]
    [Trait("Rule", "AGT-43")]
    [Trait("Rule", "AGT-45")]
    public async Task AGT43_an_idle_console_changes_after_the_copy_and_back_when_the_switch_goes_off()
    {
        var bridge = Bridge();
        _fetch = async _ =>
        {
            await UntilAsync(() => bridge.Open is not null); // a download that ends later than the start
            Install();
            return Version;
        };

        await RunAsync(bridge, async () =>
        {
            await UntilAsync(() => Log == "+inside -inside copy +outside" && bridge.Open is not null);
            Assert.Equal("outside 9.9.9", Notes.Read("runs"));
            _on = false;
            await UntilAsync(() => Log == "+inside -inside copy +outside -outside +inside" && bridge.Open is not null);
            Assert.Equal("inside", Notes.Read("runs"));
        });

        Assert.Equal(["2.229.0+abc"], _asked);
        Assert.Equal(3, File.ReadAllLines(Path.Combine(_folder, "hellos")).Distinct().Count()); // a new proof for each start
        Assert.Contains($"The console from outside, version {Version}, is downloaded and checked.", Output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-43")]
    public async Task AGT43_a_busy_console_is_not_changed()
    {
        await File.WriteAllTextAsync(Path.Combine(_folder, "busy"), "", Cancel);
        var bridge = Bridge();

        await RunAsync(bridge, async () =>
        {
            await UntilAsync(() => bridge.Open is not null);
            Install();
            await Task.Delay(500, Cancel);
            Assert.Equal("+inside", Log);
            File.Delete(Path.Combine(_folder, "busy"));
            await UntilAsync(() => Log == "+inside -inside copy +outside");
        });
    }

    [Fact]
    [Trait("Rule", "AGT-43")]
    public async Task AGT43_at_a_start_the_outside_console_runs_at_once_with_one_copy_for_the_change()
    {
        Install();
        for (var i = 0; i < 2; i++)
        {
            var bridge = Bridge();
            await RunAsync(bridge, () => UntilAsync(() => bridge.Open is not null));
        }

        Assert.Equal("copy +outside -outside +outside -outside", Log);
    }

    [Theory]
    [Trait("Rule", "AGT-43")]
    [InlineData("sleep 60", 1)]                    // it hangs: ended after ready_wait
    [InlineData("exit 1", 1)]                      // it ends before it is ready
    [InlineData("exit 0", 1)]
    [InlineData(Ready + "; exit 1", 3)]            // it is ready, but crashes again and again
    [InlineData("""echo '{"v":2,"event":"ready","port":4321}'; cat > /dev/null""", 1)] // another contract
    public async Task AGT43_an_outside_console_that_does_not_hold_gives_way_to_the_inside_one(string outside, int starts)
    {
        Install();
        var bridge = Bridge(outside);

        await RunAsync(bridge, async () =>
        {
            await UntilAsync(() => bridge.Open is not null && Notes.Read("runs") == "inside");
            Assert.False(bridge.Outgrown);
            _time.Advance(TimeSpan.FromSeconds(new OutsideOptions().RetryWait)); // a look while the outside one was ready asks again only then
            await UntilAsync(() => !_asked.IsEmpty);
        });

        Assert.Equal(starts, Log.Split(' ').Count(line => line == "+outside"));
        Assert.EndsWith("+inside -inside", Log, StringComparison.Ordinal);
        Assert.Contains($"version {Version}, did not hold. Going back to the console inside dalan; trying it again in 24 hours.", Output, StringComparison.Ordinal);
        Assert.All(_asked, than => Assert.Equal(Version, than)); // only a newer one is taken
        Assert.Contains("did not hold", Notes.Read("note"), StringComparison.Ordinal);

        // A new start does not try it either, a day later it does.
        Assert.True(Notes.Lately("failed", Version, TimeSpan.FromDays(1)));
        Assert.False(Notes.Lately("failed", "2.241.0", TimeSpan.FromDays(1)));
        _time.Advance(TimeSpan.FromDays(1));
        Assert.False(Notes.Lately("failed", Version, TimeSpan.FromDays(1)));
    }

    [Fact]
    [Trait("Rule", "AGT-43")]
    public async Task AGT43_without_a_copy_of_the_settings_there_is_no_change()
    {
        Install();
        _backup = () => throw new IOException("disk full");
        var bridge = Bridge();

        await RunAsync(bridge, () => UntilAsync(() => bridge.Open is not null));

        Assert.Equal("copy +inside -inside", Log);
        Assert.Contains("could not be copied (disk full). The console inside dalan stays.", Output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-42")]
    public async Task AGT42_closed_releases_leave_the_inside_console_and_are_asked_again_every_hour()
    {
        _fetch = _ => throw new HttpRequestException("no route");
        var bridge = Bridge();

        await RunAsync(bridge, async () =>
        {
            await UntilAsync(() => bridge.Open is not null && _asked.Count == 1);
            _time.Advance(TimeSpan.FromMinutes(59));
            await Task.Delay(300, Cancel);
            Assert.Single(_asked);
            _time.Advance(TimeSpan.FromMinutes(1));
            await UntilAsync(() => _asked.Count == 2);
        });

        Assert.Equal("+inside -inside", Log);
        Assert.Contains("The console from outside could not be downloaded (no route). Trying again in 60 min.", Output, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Rule", "AGT-44")]
    [InlineData(true, true, true)]    // the outside console is ready
    [InlineData(false, false, true)]  // no console site
    [InlineData(true, false, false)]  // only the inside console works
    public async Task AGT44_the_slim_dalan_is_looked_for_only_when_the_inside_console_is_not_needed(bool site, bool installed, bool looks)
    {
        if (installed) Install();
        var bridge = Bridge(site: site);

        await RunAsync(bridge, async () =>
        {
            if (site) await UntilAsync(() => bridge.Open is not null);
            if (looks) await UntilAsync(() => _slim > 0);
            else await Task.Delay(300, Cancel);
            Assert.Equal(looks, bridge.Outgrown);
            _on = false;
            Assert.False(bridge.Outgrown);
        });

        Assert.Equal(looks ? 1 : 0, _slim);
        Assert.Equal(site && !installed, !_asked.IsEmpty);
    }

    /// <summary>The v3 door with one signed release.</summary>
    private sealed class V3Door(string version, ECDsa key) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var file = Encoding.UTF8.GetBytes("agent " + version);
            var name = Updater.FileFor("linux", System.Runtime.InteropServices.RuntimeInformation.OSArchitecture);
            var manifest = Encoding.UTF8.GetBytes($$$"""{"version":"{{{version}}}","files":{"{{{name}}}":"{{{Convert.ToHexStringLower(SHA256.HashData(file))}}}"}}""");
            return Task.FromResult(new HttpResponseMessage
            {
                Content = new ByteArrayContent(request.RequestUri!.AbsolutePath switch
                {
                    "/downloads/v3/manifest.json" => manifest,
                    "/downloads/v3/manifest.sig" => key.SignData(manifest, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence),
                    var path when path == "/downloads/v3/" + name => file,
                    var path => throw new HttpRequestException(path),
                }),
            });
        }
    }

    [Theory]
    [Trait("Rule", "AGT-44")]
    [InlineData("3.0.0", false, true)]
    [InlineData("3.0.0", true, false)]    // it came back a moment ago
    [InlineData("2.999.0", false, false)] // the empty door gives the old door's release
    public async Task AGT44_only_a_3x_of_the_second_door_is_taken(string version, bool cameBack, bool taken)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var web = new HttpClient(new V3Door(version, key)) { BaseAddress = new Uri("https://dalan.test") };
        if (cameBack) Notes.Tried("slim", version);
        var may = 0;
        var restarted = false;
        var slim = new SlimUpdate(web, _folder, "dalan", "2.229.0", Notes, new OutsideOptions(), () => default, () =>
        {
            may++;
            return Task.FromResult(true);
        }, () => restarted = true, _output, key.ExportSubjectPublicKeyInfoPem());

        await slim.CheckAsync(Cancel);

        Assert.Equal((taken, taken, taken ? 1 : 0), (slim.Ready, restarted, may));
        Assert.Equal(taken ? version : null, Launcher.ReadPending(_folder)?.Version);
        Assert.Equal(taken || cameBack, Notes.Lately("slim", version, TimeSpan.FromDays(1)));
        Assert.Equal(taken, File.Exists(Path.Combine(_folder, version, "dalan")));
    }

    [Fact]
    [Trait("Rule", "AGT-45")]
    public void AGT45_the_command_is_the_switch_of_one_computer_and_says_what_runs()
    {
        var file = new ConfigFile(Path.Combine(_folder, "dalan.json"));
        var config = new AgentConfig(null, "dalan_k", [new("mypc", 8792, null, true, "t1")]);
        file.Save(config);
        Assert.False(ConsoleBridge.OnByDefault);
        Assert.False(ConsoleBridge.IsOn(file, last: true));

        string Say(params string[] args)
        {
            using var said = new StringWriter();
            Assert.Equal(0, OutsideCommand.Run(args, file, Notes, said));
            return said.ToString();
        }

        Assert.Equal(["The console from outside: off", "The last console that was ready: inside"], Say().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()));
        Assert.StartsWith("On.", Say("on"), StringComparison.Ordinal); // also with no notes yet
        Assert.True(ConsoleBridge.IsOn(file, last: false));
        Assert.Equal(("dalan_k", config.Sites.Single()), (file.Load().Key, file.Load().Sites.Single()));

        Notes.Tried("failed", Version);
        Notes.Write("runs", "outside 2.240.0");
        Notes.Write("note", "what happened");
        Assert.Contains("ready: outside 2.240.0", Say(), StringComparison.Ordinal);
        Assert.Contains("what happened", Say(), StringComparison.Ordinal);
        Say("on"); // by hand: the version that failed gets a new try
        Assert.False(Notes.Lately("failed", Version, TimeSpan.FromDays(1)));

        Say("off");
        Assert.False(ConsoleBridge.IsOn(file, last: true));
        Assert.Throws<AgentStopException>(() => OutsideCommand.Run(["maybe"], file, Notes, TextWriter.Null));

        File.WriteAllText(file.Path, "{"); // half written: what it said before
        Assert.True(ConsoleBridge.IsOn(file, last: true));
    }
}
