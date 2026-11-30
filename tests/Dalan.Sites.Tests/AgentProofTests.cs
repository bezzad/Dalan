using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net.WebSockets;
using Dalan.Agent;
using Dalan.Sites.Tunnel;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>AGT-20 to AGT-23: the app can trust its own agent; the agent never hangs, works behind a firewall and says what it serves.</summary>
public class AgentProofTests(PostgresServer postgres)
{
    private static string TempFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dalan-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>A loopback port where nothing listens.</summary>
    private static int ClosedPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>The agent writes from its own thread: read under the synchronized writer's lock.</summary>
    private static string Text(TextWriter output, StringWriter text)
    {
        lock (output) return text.ToString();
    }

    private static async Task WaitForAsync(Func<bool> done)
    {
        for (var i = 0; i < 500 && !done(); i++) await Task.Delay(10, Cancel);
        Assert.True(done());
    }

    [Fact]
    [Trait("Rule", "AGT-20")]
    public async Task AGT20_the_agent_adds_its_own_header_and_a_visitors_copy_never_reaches_the_app()
    {
        await using var app = await StartAsync(postgres);
        var (browser, _, key) = await app.BuilderAsync();
        var folder = TempFolder();
        await File.WriteAllTextAsync(Path.Combine(folder, "app-key"), " s3cret \n", Cancel);
        var added = LocalHeaders.Of([new SiteEntry("mysite", 3000, new() { ["X-App-Key"] = "@~/app-key" })], folder);
        var local = FakeLocalApp.Text("hi");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = app.RealAgent(key, local, added: added).RunAsync([new("mysite", 3000)], stop.Token);
        await browser.WaitOnlineAsync("mysite");
        using var forged = new HttpRequestMessage(HttpMethod.Get, "/");
        forged.Headers.Add("X-App-Key", "a guess");

        var page = await app.Visitor("mysite").SendAsync(forged, Cancel);

        Assert.Equal("hi", await page.Content.ReadAsStringAsync(Cancel));
        var (got, _) = Assert.Single(local.Got);
        Assert.Equal("s3cret", Assert.Single(got.Headers.GetValues("X-App-Key")));
        await stop.CancelAsync();
        await run;
    }

    [Fact]
    [Trait("Rule", "AGT-20")]
    public void AGT20_headers_are_saved_kept_by_http_and_checked_at_start()
    {
        var folder = TempFolder();
        var file = new ConfigFile(Path.Combine(folder, "dalan.json"));
        var site = new SiteEntry("mysite", 3000, new() { ["X-App-Key"] = "@~/app-key" });
        file.Save(new AgentConfig(null, "dalan_abc", [site], "socks5://127.0.0.1:1080"));

        var loaded = file.Load();
        var (sites, saved) = CommandLine.Resolve([(3001, "mysite")], loaded);

        Assert.Equal("socks5://127.0.0.1:1080", loaded.Proxy);
        Assert.Equal("@~/app-key", Assert.Single(sites).Headers!["X-App-Key"]);
        Assert.Equal(3001, Assert.Single(saved.Sites).Port);
        Assert.Equal("@~/app-key", saved.Sites[0].Headers!["X-App-Key"]);
        // A missing file, a header that belongs to Dalan or HTTP, or a value of more lines stops the agent at start.
        Assert.Throws<AgentStopException>(() => LocalHeaders.Of([site], folder));
        Assert.Throws<AgentStopException>(() => LocalHeaders.Of([new SiteEntry("a", 1, new() { ["X-Dalan-User"] = "x" })], folder));
        Assert.Throws<AgentStopException>(() => LocalHeaders.Of([new SiteEntry("a", 1, new() { ["Host"] = "x" })], folder));
        Assert.Throws<AgentStopException>(() => LocalHeaders.Of([new SiteEntry("a", 1, new() { ["X-App-Key"] = "a\nb" })], folder));
        Assert.Empty(LocalHeaders.Of([new SiteEntry("a", 1)], folder));
    }

    [Fact]
    [Trait("Rule", "AGT-21")]
    public async Task AGT21_the_log_says_when_the_sites_are_online_again()
    {
        await using var app = await StartAsync(postgres);
        var (browser, _, key) = await app.BuilderAsync();
        using var text = new StringWriter();
        var output = TextWriter.Synchronized(text);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = app.RealAgent(key, FakeLocalApp.Text("back"), output).RunAsync([new("mysite", 3000)], stop.Token);
        await browser.WaitOnlineAsync("mysite");
        var hub = app.Services.GetRequiredService<TunnelHub>();

        hub.End(hub.Find("mysite")!);

        await WaitForAsync(() => Text(output, text).Contains("Online again.", StringComparison.Ordinal));
        await stop.CancelAsync();
        await run;
    }

    [Fact]
    [Trait("Rule", "AGT-21")]
    public async Task AGT21_a_websocket_connect_with_no_answer_fails_instead_of_hanging()
    {
        // The port takes the TCP connection and then says nothing, like a network that drops the packets.
        var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        try
        {
            var address = new Uri($"ws://127.0.0.1:{((IPEndPoint)silent.LocalEndpoint).Port}/api/tunnel/sessions/x/ws");
            var started = DateTime.UtcNow;

            var failed = await Assert.ThrowsAsync<WebSocketException>(() => TunnelClient.RealWebSocket(address, "dalan_x", Cancel));

            Assert.Contains("no answer", failed.Message, StringComparison.Ordinal);
            Assert.InRange(DateTime.UtcNow - started, TunnelClient.ConnectTimeout - TimeSpan.FromSeconds(1), TunnelClient.ConnectTimeout * 2);
        }
        finally
        {
            silent.Stop();
        }
    }

    [Fact]
    [Trait("Rule", "AGT-22")]
    public void AGT22_the_proxy_of_the_config_file_is_checked()
    {
        Assert.Null(AgentProxy.Of(AgentConfig.Empty));
        var proxy = Assert.IsType<WebProxy>(AgentProxy.Of(AgentConfig.Empty with { Proxy = "socks5://127.0.0.1:1080" }));
        Assert.Equal(new Uri("socks5://127.0.0.1:1080"), proxy.Address);
        Assert.Throws<AgentStopException>(() => AgentProxy.Of(AgentConfig.Empty with { Proxy = "127.0.0.1:1080" }));
        Assert.Throws<AgentStopException>(() => AgentProxy.Of(AgentConfig.Empty with { Proxy = "ftp://127.0.0.1" }));
    }

    [Fact]
    [Trait("Rule", "AGT-22")]
    public async Task AGT22_when_dalan_cannot_be_reached_the_agent_says_once_how_to_use_a_proxy()
    {
        using var text = new StringWriter();
        var output = TextWriter.Synchronized(text);
        using var server = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{ClosedPort()}") };
        using var local = new LocalForwarder(FakeLocalApp.Text("hi"));
        var client = new TunnelClient(server, "dalan_x", TunnelClient.RealWebSocket, local, output) { FirstWait = TimeSpan.FromMilliseconds(5) };
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = client.RunAsync([new("mysite", 3000)], stop.Token);

        await WaitForAsync(() => Text(output, text).Split("Cannot reach Dalan").Length > 3);
        await stop.CancelAsync();
        await run;

        Assert.Single(Text(output, text).Split(Environment.NewLine), line => line == TunnelClient.ProxyHint);
    }

    [Fact]
    [Trait("Rule", "AGT-23")]
    public async Task AGT23_status_says_which_sites_this_computer_does_not_serve()
    {
        await using var app = await StartAsync(postgres);
        var (browser, _, key) = await app.BuilderAsync();
        await browser.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = app.RealAgent(key, FakeLocalApp.Text("hi")).RunAsync([new("mysite", 3000)], stop.Token);
        await browser.WaitOnlineAsync("mysite");

        var lines = (await TunnelClient.StatusAsync(app.CreateClient(), key, ["mysite"])).Split(Environment.NewLine);

        Assert.Contains($"mysite  https://mysite.{Domain}  online", lines);
        Assert.Contains($"shop  https://shop.{Domain}  offline  (not on this computer: dalan http <port> --name shop)", lines);
        await stop.CancelAsync();
        await run;
    }
}
