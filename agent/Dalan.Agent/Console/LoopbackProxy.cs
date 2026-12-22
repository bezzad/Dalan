using System.Net;
using System.Net.Security;
using System.Net.Sockets;

namespace Dalan.WebConsole;

// Keep a stable local address across restarts. Once the selected route fails, connections
// fail closed. No changes to HttpClient.DefaultProxy, process-wide environment or OS routes.
public sealed class LoopbackProxy : IDisposable
{
    readonly TcpListener listener = new(IPAddress.Loopback, 0);
    readonly CancellationTokenSource stop = new();
    public volatile Uri? Target;
    /// <summary>CON-372: Stop was pressed: whoever still has this address goes straight out.</summary>
    public volatile bool Direct;
    public string Address => $"{(Target?.Scheme is { } scheme && scheme.StartsWith("socks") ? scheme : "http")}://{listener.LocalEndpoint}";

    public LoopbackProxy()
    {
        listener.Start();
        _ = Accept(stop.Token);
    }

    async Task Accept(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(token);
                if (Target is { } target) _ = Relay(client, target, token);
                else client.Dispose();
            }
        }
        catch (Exception) when (token.IsCancellationRequested) { }
    }

    static async Task Relay(TcpClient client, Uri target, CancellationToken token)
    {
        using var upstream = new TcpClient();
        using (client)
        try
        {
            await upstream.ConnectAsync(target.Host, target.Port, token);
            using var tls = target.Scheme == "https" ? new SslStream(upstream.GetStream()) : null;
            if (tls != null) await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = target.Host }, token);
            Stream remote = tls is null ? upstream.GetStream() : tls;
            var local = client.GetStream();
            await await Task.WhenAny(local.CopyToAsync(remote, token), remote.CopyToAsync(local, token));
        }
        catch (Exception) { /* closing either half closes the other */ }
    }

    public void Dispose()
    {
        stop.Cancel();
        listener.Stop();
        stop.Dispose();
    }
}
