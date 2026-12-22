using System.Collections.Concurrent;
using System.Text.Json;
using Dalan.Agent;
using Dalan.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>SITE-67: a real MCP server on a local port, the real agent, and the official MCP client at the site's public address.</summary>
public class LocalMcpTests(PostgresServer postgres)
{
    /// <summary>The last protocol version with <c>initialize</c> that the assistants speak.</summary>
    private const string ProtocolVersion = "2025-11-25";

    [Theory]
    [Trait("Rule", "SITE-67")]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task SITE67_assistant_uses_a_local_mcp_server_at_the_public_address(bool webSocket, bool stateless)
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var methods = new ConcurrentQueue<string>();
        await using var local = await LocalServerAsync(stateless, release.Task, methods);
        await using var app = await StartAsync(postgres);
        var (browser, _, key) = await app.BuilderAsync();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        using var handler = LocalForwarder.RealHandler();
        var run = app.RealAgent(key, handler, webSocket: webSocket).RunAsync([new("mysite", new Uri(local.Urls.Single()).Port)], stop.Token);
        await browser.WaitOnlineAsync("mysite");

        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri($"https://mysite.{Domain}/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            app.Visitor("mysite"), ownsHttpClient: true);
        await using (var client = await McpClient.CreateAsync(transport, new McpClientOptions { ProtocolVersion = ProtocolVersion }, cancellationToken: Cancel))
        {
            var tools = await client.ListToolsAsync(cancellationToken: Cancel);
            var progress = new FirstProgress();
            var call = client.CallToolAsync("count", new Dictionary<string, object?> { ["name"] = "Sara" }, progress, cancellationToken: Cancel).AsTask();
            // The tool waits until the test lets it go, so its progress can only come from a stream.
            var first = await progress.Got.WaitAsync(TimeSpan.FromSeconds(30), Cancel);
            var finishedEarly = call.IsCompleted;
            release.SetResult();
            var result = await call;

            Assert.Equal("home-mcp", client.ServerInfo?.Name);
            Assert.Equal("count", Assert.Single(tools).Name);
            Assert.Equal("half way", first.Message);
            Assert.False(finishedEarly);
            Assert.Equal("done for Sara", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        }

        Assert.Equal(["initialize", "tools/list", "tools/call"], methods.Where(m => !m.StartsWith("notifications/", StringComparison.Ordinal)));
        await stop.CancelAsync();
        await Task.WhenAny(run);
    }

    /// <summary>An MCP server on a free local port with one tool: it reports progress, waits for <paramref name="release"/>, then answers.</summary>
    private static async Task<WebApplication> LocalServerAsync(bool stateless, Task release, ConcurrentQueue<string> methods)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var count = McpServerTool.Create(async (string name, IProgress<ProgressNotificationValue> progress, CancellationToken cancellationToken) =>
        {
            progress.Report(new ProgressNotificationValue { Progress = 1, Total = 2, Message = "half way" });
            await release.WaitAsync(cancellationToken);
            return $"done for {name}";
        }, new McpServerToolCreateOptions { Name = "count" });
        builder.Services.AddMcpServer(server => server.ServerInfo = new() { Name = "home-mcp", Version = "1" })
            .WithHttpTransport(http => http.Stateless = stateless)
            .WithTools([count]);
        var app = builder.Build();
        app.Use(async (http, next) =>
        {
            if (HttpMethods.IsPost(http.Request.Method))
            {
                http.Request.EnableBuffering();
                using var body = await JsonDocument.ParseAsync(http.Request.Body, cancellationToken: http.RequestAborted);
                if (body.RootElement.TryGetProperty("method", out var method)) methods.Enqueue(method.GetString()!);
                http.Request.Body.Position = 0;
            }

            await next(http);
        });
        app.MapMcp("/mcp");
        await app.StartAsync(Cancel);
        return app;
    }

    /// <summary>Keeps the first progress, at once and with no thread hop.</summary>
    private sealed class FirstProgress : IProgress<ProgressNotificationValue>
    {
        private readonly TaskCompletionSource<ProgressNotificationValue> _got = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ProgressNotificationValue> Got => _got.Task;

        public void Report(ProgressNotificationValue value) => _got.TrySetResult(value);
    }
}
