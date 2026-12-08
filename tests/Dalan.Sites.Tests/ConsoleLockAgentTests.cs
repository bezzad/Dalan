using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Agent;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>AGT-35, AGT-36: the agent's half of the console lock (SITE-62) and of the proof for a passkey link (SITE-60).</summary>
public class ConsoleLockAgentTests(PostgresServer postgres)
{
    private static readonly string[] MyPc = ["mypc"];

    /// <summary>A clock after every code's time: the wait for an approval ends at once.</summary>
    private sealed class Late : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.MaxValue.AddDays(-1);
    }

    [Fact]
    [Trait("Rule", "AGT-35")]
    public void AGT35_the_proof_is_made_once_in_a_folder_only_its_owner_reads()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dalan-proof-" + Path.GetRandomFileName(), "console");
        try
        {
            var first = ConsoleProof.ReadOrCreate("mypc", folder);
            var again = ConsoleProof.ReadOrCreate("mypc", folder);

            Assert.Equal(first, again);
            Assert.True(first.Length >= 40);
            Assert.NotEqual(first, ConsoleProof.ReadOrCreate("other", folder));
            Assert.Throws<AgentStopException>(() => ConsoleProof.ReadOrCreate("../etc", folder));
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(folder, "mypc.key")));
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
            }
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(folder)!, recursive: true);
        }
    }

    [Fact]
    [Trait("Rule", "AGT-35")]
    public void AGT35_the_proof_command_needs_root_and_the_lock_token_stays_in_the_config()
    {
        if (!ConsoleProof.Elevated())
            Assert.Throws<AgentStopException>(() => ConsoleProof.Run(["mypc"], TextWriter.Null));
        Assert.Throws<AgentStopException>(() => ConsoleProof.Run([], TextWriter.Null));

        var config = new AgentConfig(null, "dalan_k", [new("mypc", 8792, null, true, "t1")]);
        Assert.Equal("t1", ConsoleSetup.WithConsole(config, "mypc", 8792).Sites.Single().Lock);
        Assert.Equal("t2", ConsoleSetup.WithConsole(config, "mypc", 8792, "t2").Sites.Single().Lock);
        // "dalan http 8792 --name mypc" keeps the token; another port is another site.
        Assert.Equal("t1", CommandLine.Resolve([(8792, "mypc")], config).Sites.Single().Lock);
        Assert.Null(CommandLine.Resolve([(5000, "mypc")], config).Sites.Single().Lock);
        Assert.Equal(new Dictionary<string, string> { ["mypc"] = "t1" }, TunnelClient.Locks([.. config.Sites, new("shop", 3000)]));
        Assert.Null(TunnelClient.Locks([new("shop", 3000)]));
        // The config file keeps it.
        var json = JsonSerializer.Serialize(config, AgentJson.Default.AgentConfig);
        Assert.Contains("\"lock\":\"t1\"", json, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-35")]
    public async Task AGT35_setup_locks_the_first_time_and_another_computer_waits_for_an_approval()
    {
        await using var app = await StartAsync(postgres);
        var (builder, _, key) = await app.BuilderAsync();
        var server = app.CreateClient();
        var proof = ConsoleProof.NewToken();
        var tunnel = ConsoleProof.NewToken();
        using var said = new StringWriter();

        var ready = await ConsoleSetup.ReserveAsync(server, key, "mypc", async site =>
        {
            Assert.True(await ConsoleSetup.LockAsync(server, key, site.Name, proof, tunnel, said));
            return proof;
        });

        Assert.Contains("locked to this computer", said.ToString(), StringComparison.Ordinal);
        Assert.NotNull(ready.PasskeyLink);
        var site = (await builder.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites")[0];
        Assert.True(site.GetProperty("locked").GetBoolean());
        // The tunnel needs the token of the lock.
        var agent = app.Agent(key);
        Assert.Equal(HttpStatusCode.OK, (await agent.PostAsJsonAsync("/api/tunnel/sessions",
            new { sites = MyPc, locks = new Dictionary<string, string> { ["mypc"] = tunnel } }, Cancel)).StatusCode);
        var refused = await agent.OpenAsync("mypc");
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("console_locked", await refused.ErrorCodeAsync());

        // Another computer: a code to approve, and the wait ends when the code is too old.
        using var other = new StringWriter();
        Assert.False(await ConsoleSetup.LockAsync(server, key, "mypc", ConsoleProof.NewToken(), ConsoleProof.NewToken(), other,
            TimeSpan.Zero, new Late()));
        var text = other.ToString();
        Assert.Matches(@"Type this code there: \d{6}", text);
        Assert.Contains($"https://mypc.{Domain}/.dalan/passkey/device", text, StringComparison.Ordinal);
        Assert.Contains("too old", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-36")]
    public async Task AGT36_a_locked_owner_gets_a_link_only_with_the_proof()
    {
        await using var app = await StartAsync(postgres);
        var (_, _, key) = await app.BuilderAsync();
        var server = app.CreateClient();
        var proof = ConsoleProof.NewToken();
        await ConsoleSetup.ReserveAsync(server, key, "mypc",
            async site => await ConsoleSetup.LockAsync(server, key, site.Name, proof, ConsoleProof.NewToken(), TextWriter.Null) ? proof : null);
        var link = CommandLine.Parse(["passkey", "link"]);
        var asked = new List<string>();

        var none = await Assert.ThrowsAsync<AgentStopException>(() => PasskeyCommands.RunAsync(server, key, link, consoleSite: "mypc"));
        var refused = await Assert.ThrowsAsync<AgentStopException>(() =>
            PasskeyCommands.RunAsync(server, key, link, consoleSite: "mypc", proof: _ => (null, "sudo did not allow it")));
        var text = await PasskeyCommands.RunAsync(server, key, link, consoleSite: "mypc", proof: site =>
        {
            asked.Add(site);
            return (proof, null);
        });
        var wrong = await Assert.ThrowsAsync<ServerRefusedException>(() =>
            PasskeyCommands.RunAsync(server, key, link, consoleSite: "mypc", proof: _ => (ConsoleProof.NewToken(), null)));

        Assert.Equal(PasskeyCommands.NoProof, none.Message);
        Assert.Contains("sudo did not allow it", refused.Message, StringComparison.Ordinal);
        Assert.Equal(["mypc"], asked);
        Assert.Contains($"https://mypc.{Domain}/.dalan/passkey/register#", text, StringComparison.Ordinal);
        Assert.Contains("scan this QR", text, StringComparison.Ordinal);
        Assert.Equal("passkey_proof_required", wrong.Error);
        // Reset: with no proof nothing is removed and no link is made.
        await Assert.ThrowsAsync<AgentStopException>(() => PasskeyCommands.RunAsync(server, key, CommandLine.Parse(["passkey", "reset"]), consoleSite: "mypc"));
    }

    [Fact]
    [Trait("Rule", "AGT-36")]
    public void AGT36_the_link_text_ends_with_the_QR()
    {
        var link = new PasskeyLink("vault", "https://vault.sites.test/.dalan/passkey/register#t0k", DateTimeOffset.UnixEpoch, " ▀▄█\n █▀▄\n");
        var text = PasskeyLinkText.Of(link, opened: false, hyperlink: false);

        Assert.EndsWith(" ▀▄█\n █▀▄", text, StringComparison.Ordinal);
        Assert.Contains("scan this QR", text, StringComparison.Ordinal);
        Assert.DoesNotContain("scan this QR", PasskeyLinkText.Of(link with { Qr = null }, false, false), StringComparison.Ordinal);
    }
}
