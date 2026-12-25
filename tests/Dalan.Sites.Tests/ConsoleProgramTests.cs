using System.Net;
using System.Text.Json;
using Dalan.Agent;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>AGT-38, AGT-39: dalan's half of contract v1. The console here is a small shell script; the two real programs meet
/// in tests/contract/console_contract.sh.</summary>
public sealed class ConsoleProgramTests : IDisposable
{
    private readonly PostgresServer _postgres;
    private readonly string _folder = Directory.CreateTempSubdirectory("dalan-console-").FullName;
    private readonly StringWriter _outputText = new(), _errorText = new();
    private readonly TextWriter _output, _errors;
    private readonly List<int> _waits = [];

    public ConsoleProgramTests(PostgresServer postgres)
    {
        _postgres = postgres;
        (_output, _errors) = (TextWriter.Synchronized(_outputText), TextWriter.Synchronized(_errorText));
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        _output.Dispose();
        _errors.Dispose();
    }

    private string Output { get { lock (_output) return _outputText.ToString(); } }

    private string Errors { get { lock (_errors) return _errorText.ToString(); } }

    private const string Ready = """echo '{"v":1,"event":"ready","port":4321,"version":"9.9.9"}'""";

    /// <summary>A console that runs <paramref name="script"/>; $D is this test's folder, the arguments follow.</summary>
    private ConsoleProgram Program(string script, ConsoleTimes? times = null, Func<int, bool>? ends = null, ConsoleUpdateSource? update = null) =>
        new("/bin/sh", ["-c", $"D='{_folder}'; {script}", "console"], times ?? new(1, 3, 1, 1), _output, _errors)
        {
            Delay = (wait, _) =>
            {
                _waits.Add((int)wait.TotalSeconds);
                return Task.CompletedTask;
            },
            EndsDalan = ends ?? (_ => false),
            Update = update,
        };

    private string Read(string name) => File.ReadAllText(Path.Combine(_folder, name));

    private static async Task UntilAsync(Func<bool> done)
    {
        for (var i = 0; i < 1000 && !done(); i++) await Task.Delay(10, Cancel);
        Assert.True(done());
    }

    [Fact]
    [Trait("Rule", "AGT-38")]
    [Trait("Rule", "CON-85")]
    public async Task AGT38_the_proof_goes_only_through_stdin_and_the_door_is_open_only_between_ready_and_stopped()
    {
        var program = Program($$"""
            read -r hello; echo "$hello" > "$D/hello"; env > "$D/env"; echo "$*" > "$D/args"
            echo "$hello"; echo "$hello" >&2; echo 'a log line'; echo '{"a":"log line too"}'
            while [ ! -e "$D/go" ]; do sleep 0.02; done
            {{Ready}}
            read -r ask; echo "$ask" > "$D/ask"
            echo '{"event":"stopped"}'; cat > /dev/null
            """);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = program.RunAsync(Task.FromResult("mypc.dalans.ir"), stop.Token);

        await UntilAsync(() => Output.Contains("log line too", StringComparison.Ordinal));
        Assert.Null(program.Open);
        Assert.False(await program.BusyAsync(Cancel)); // nothing runs there that an update could disturb
        await File.WriteAllTextAsync(Path.Combine(_folder, "go"), "", Cancel);
        await UntilAsync(() => program.Open is not null);
        var door = program.Open!;
        Assert.True(await program.BusyAsync(Cancel)); // no answer in time
        await UntilAsync(() => program.Open is null);
        await stop.CancelAsync();
        await run;

        var hello = JsonDocument.Parse(Read("hello")).RootElement;
        Assert.Equal(["v", "proof", "host"], hello.EnumerateObject().Select(p => p.Name));
        Assert.Equal((1, "mypc.dalans.ir", 4321), (hello.GetProperty("v").GetInt32(), hello.GetProperty("host").GetString(), door.Port));
        Assert.Matches("^[0-9a-f]{64}$", door.Proof);
        Assert.Equal(door.Proof, hello.GetProperty("proof").GetString());
        Assert.Equal("""{"v":1,"ask":"busy"}""", Read("ask").Trim());
        Assert.Equal("start --tunnel", Read("args").Trim());
        foreach (var seen in new[] { Read("env"), Output, Errors }) Assert.DoesNotContain(door.Proof, seen, StringComparison.Ordinal);
        Assert.Contains("a log line", Output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-38")]
    public async Task AGT38_another_contract_is_ended_and_gets_nothing()
    {
        var program = Program("""read -r h; echo x >> "$D/runs"; echo '{"v":2,"event":"ready","port":4321}'; cat > /dev/null; sleep 60""");

        await program.RunAsync(Task.FromResult("h"), Cancel).WaitAsync(TimeSpan.FromSeconds(20), Cancel);

        Assert.Null(program.Open);
        Assert.Single(File.ReadAllLines(Path.Combine(_folder, "runs")));
        Assert.Contains("contract 2", Errors, StringComparison.Ordinal);
        Assert.Contains("The console did not start", Output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-38")]
    public async Task AGT38_a_visitor_reaches_the_console_only_through_an_open_door()
    {
        await using var app = await StartAsync(_postgres);
        var (browser, _, key) = await app.BuilderAsync();
        var got = new List<(Uri? Address, string? Proof)>();
        using var local = new FakeLocalApp(request =>
        {
            lock (got) got.Add((request.RequestUri, request.Headers.TryGetValues(ConsoleProgram.ProofHeader, out var proof) ? string.Join("|", proof) : null));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("ok") });
        });
        ConsoleProgram.Door? door = null;
        var client = app.RealAgent(key, local, console: ("mypc", () => door));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = client.RunAsync([new("mypc", 8792, null, true), new("shop", 3000)], stop.Token);
        await browser.WaitOnlineAsync("mypc");
        await browser.WaitOnlineAsync("shop");

        async Task<HttpStatusCode> VisitAsync(string site)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/");
            request.Headers.Add(ConsoleProgram.ProofHeader, "a guess");
            using var answer = await app.Visitor(site).SendAsync(request, Cancel);
            return answer.StatusCode;
        }

        Assert.Equal(HttpStatusCode.BadGateway, await VisitAsync("mypc"));
        Assert.Empty(got);
        door = new(9001, "p1");
        Assert.Equal(HttpStatusCode.OK, await VisitAsync("mypc"));
        Assert.Equal((9001, "127.0.0.1", "p1"), (got[0].Address!.Port, got[0].Address!.Host, got[0].Proof));
        door = null;
        Assert.Equal(HttpStatusCode.BadGateway, await VisitAsync("mypc"));
        Assert.Equal(HttpStatusCode.OK, await VisitAsync("shop"));
        Assert.Equal((3000, "localhost"), (got[1].Address!.Port, got[1].Address!.Host));
        Assert.Equal(2, got.Count);
        await stop.CancelAsync();
        await run;
    }

    [Fact]
    [Trait("Rule", "AGT-39")]
    public async Task AGT39_a_crash_starts_it_again_after_a_growing_pause_and_code_2_ends_it()
    {
        // Ends with 1, 1, 143, 1 and then 2.
        var program = Program("""read -r h; echo "$h" >> "$D/runs"; case $(wc -l < "$D/runs" | tr -d ' ') in 3) exit 143 ;; 5) echo why >&2; exit 2 ;; *) exit 1 ;; esac""");

        await program.RunAsync(Task.FromResult("h"), Cancel).WaitAsync(TimeSpan.FromSeconds(30), Cancel);

        Assert.Equal([1, 2, 3, 3], _waits);
        Assert.Equal(5, File.ReadAllLines(Path.Combine(_folder, "runs")).Distinct().Count()); // a new proof each time
        Assert.Contains("The console stopped with exit code 143. Starting it again in 3 s.", Output, StringComparison.Ordinal);
        Assert.EndsWith("The console did not start (see above).", Output.Trim(), StringComparison.Ordinal);
        Assert.Equal("why", Errors.Trim());
    }

    [Theory]
    [Trait("Rule", "AGT-39")]
    [InlineData("exit 0", null)]
    [InlineData("exit 75", 75)]
    public async Task AGT39_a_wanted_end_or_an_update_is_not_started_again(string script, int? asked)
    {
        int? code = null;
        var program = Program(script, ends: c =>
        {
            code = c;
            return true;
        });

        await program.RunAsync(Task.FromResult("h"), Cancel).WaitAsync(TimeSpan.FromSeconds(20), Cancel);

        Assert.Equal(asked, code);
        Assert.Empty(_waits);
        Assert.Equal("", Output);
    }

    [Theory]
    [Trait("Rule", "AGT-39")]
    [InlineData("cat > /dev/null; echo closed > \"$D/end\"", true)]
    [InlineData("while :; do sleep 0.1; done", false)] // it does not listen: ended after stop_wait
    public async Task AGT39_a_stop_closes_stdin_and_leaves_no_process(string script, bool clean)
    {
        var program = Program($"echo $$ > \"$D/pid\"; read -r h; {Ready}; {script}");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = program.RunAsync(Task.FromResult("h"), stop.Token);
        await UntilAsync(() => program.Open is not null);

        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10), Cancel);

        Assert.Null(program.Open);
        Assert.Equal(clean, File.Exists(Path.Combine(_folder, "end")));
        Assert.False(Directory.Exists($"/proc/{Read("pid").Trim()}"));
    }

    [Fact]
    [Trait("Rule", "AGT-39")]
    [Trait("Rule", "CON-67")]
    public async Task AGT39_an_update_waits_while_the_console_says_busy()
    {
        var program = Program($$"""
            read -r h; {{Ready}}
            read -r a; echo '{"v":1,"event":"busy","busy":true}'
            read -r a; echo '{"v":1,"event":"busy","busy":false}'
            cat > /dev/null
            """, new ConsoleTimes(1, 3, 2, 20));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = program.RunAsync(Task.FromResult("h"), stop.Token);
        await UntilAsync(() => program.Open is not null);

        Assert.True(await program.BusyAsync(Cancel));
        Assert.False(await program.BusyAsync(Cancel));

        await stop.CancelAsync();
        await run;
    }

    [Fact]
    [Trait("Rule", "AGT-39")]
    [Trait("Rule", "CON-53")]
    public async Task AGT39_the_consoles_update_ends_dalan_with_the_launchers_code_and_only_then()
    {
        Assert.Null(ConsoleUpdate.ExitCode(_folder, "2.5.0"));
        await File.WriteAllTextAsync(Path.Combine(_folder, "current"), "2.5.0\n", Cancel);
        Assert.Null(ConsoleUpdate.ExitCode(_folder, "2.5.0+abc"));
        await File.WriteAllTextAsync(Path.Combine(_folder, "current"), "2.6.0\n", Cancel);
        Assert.Equal(ConsoleUpdate.RestartCode, ConsoleUpdate.ExitCode(_folder, "2.5.0"));
        Launcher.WritePending(_folder, "2.7.0", TimeSpan.FromSeconds(60));
        Assert.Equal(Launcher.UpdateExitCode, ConsoleUpdate.ExitCode(_folder, "2.5.0"));

        // The first line names Dalan and the proxy only when there is something to look for.
        var program = Program("""read -r h; echo "$h" > "$D/hello"; exit 0""", update: new ConsoleUpdateSource("https://dalanet.ir", "socks5://h:1"));
        await program.RunAsync(Task.FromResult("h"), Cancel);
        var update = JsonDocument.Parse(Read("hello")).RootElement.GetProperty("update");
        Assert.Equal(("https://dalanet.ir", "socks5://h:1"), (update.GetProperty("server").GetString(), update.GetProperty("proxy").GetString()));
    }

    [Fact]
    [Trait("Rule", "AGT-38")]
    public void AGT38_the_host_of_an_older_config_comes_from_the_session_and_is_saved()
    {
        var file = new ConfigFile(Path.Combine(_folder, "dalan.json"));
        file.Save(new AgentConfig(null, "dalan_k", [new("shop", 3000), new("mypc", 8792, null, true, "t1")]));
        var session = new SessionOpened("s", [new("shop", "https://shop.dalans.ir"), new("mypc", "https://mypc.dalans.ir")], 10);

        Assert.Equal("mypc.dalans.ir", ConsoleSetup.HostOf(session, "mypc", file));
        Assert.Null(ConsoleSetup.HostOf(session, "gone", file));

        var saved = file.Load();
        Assert.Equal(new SiteEntry("mypc", 8792, null, true, "t1", "mypc.dalans.ir"), saved.Sites[1]);
        Assert.Null(saved.Sites[0].Host);
        // It stays with the console site, also after "dalan http 8792 --name mypc" and a new setup.
        Assert.Equal("mypc.dalans.ir", CommandLine.Resolve([(8792, "mypc")], saved).Sites.Single().Host);
        Assert.Null(CommandLine.Resolve([(5000, "mypc")], saved).Sites.Single().Host);
        Assert.Equal("mypc.dalans.ir", ConsoleSetup.WithConsole(saved, "mypc", 8792).Sites.Single(s => s.Console == true).Host);
        Assert.Equal("localhost:8443", ConsoleSetup.Authority("https://localhost:8443"));
    }

    [Fact]
    [Trait("Rule", "AGT-39")]
    public void AGT39_the_times_are_settings_of_the_config_file()
    {
        var file = new ConfigFile(Path.Combine(_folder, "dalan.json"));
        File.WriteAllText(file.Path, """{"key":"k","sites":[],"console_times":{"max_wait":5}}""");

        Assert.Equal(new ConsoleTimes(1, 5, 8, 15), file.Load().ConsoleTimes);
    }
}
