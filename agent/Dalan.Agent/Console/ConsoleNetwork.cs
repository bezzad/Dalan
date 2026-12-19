using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text.Json.Nodes;

namespace Dalan.WebConsole;

sealed class NetworkRecovery
{
    int misses;
    double next, delay;
    public string State { get; private set; } = "orange";

    public bool Record(bool ok, double now, int threshold, int interval, int ceiling)
    {
        if (ok)
        {
            State = "green";
            misses = 0;
            delay = next = 0;
            return false;
        }
        State = ++misses >= threshold ? "red" : "orange";
        if (misses < threshold || now < next) return false;
        delay = Math.Min(ceiling, delay == 0 ? interval : delay * 2);
        next = now + delay;
        return true;
    }
}

// Keep a stable local address across restarts. Once the selected route fails, connections
// fail closed. No changes to HttpClient.DefaultProxy, process-wide environment or OS routes.
sealed class LoopbackProxy : IDisposable
{
    readonly TcpListener listener = new(IPAddress.Loopback, 0);
    readonly CancellationTokenSource stop = new();
    public volatile Uri? Target;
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

static class ConsoleNetwork
{
    static readonly object Gate = new();
    static readonly AutoResetEvent Changed = new(false);
    static NetworkRecovery recovery = new();
    static LoopbackProxy? proxy;
    static Process? child;
    static volatile string? address;
    static int revision;
    static string knownVersion = "", knownFile = "";
    static DateTime knownStamp;
    static JsonObject Saved => Store.Doc.O("network");
    static string Mode => Saved.Str("mode", "off");
    public static string? Address => address;

    public static IEnumerable<KeyValuePair<string, string>> Variables()
    {
        if (address is not { } local) yield break;
        foreach (var key in new[] { "HTTPS_PROXY", "ALL_PROXY", "HTTP_PROXY", "NO_PROXY" })
        {
            var value = key == "NO_PROXY" ? "localhost,127.0.0.1,::1" : local;
            yield return new(key, value);
            yield return new(key.ToLowerInvariant(), value);
        }
    }

    public static void Apply(IDictionary<string, string?> env)
    {
        foreach (var (key, value) in Variables()) env[key] = value;
    }

    static string Version()
    {
        var file = SingBox.Binary ?? "";
        var stamp = file.Length > 0 ? File.GetLastWriteTimeUtc(file) : default;
        if (file != knownFile || stamp != knownStamp)
        {
            knownVersion = SingBox.Installed();
            knownFile = file;
            knownStamp = stamp;
        }
        return knownVersion;
    }

    static JsonObject Status() => new()
    {
        ["mode"] = Mode, ["state"] = Mode == "off" ? "off" : recovery.State,
        ["version"] = Version(), ["saved"] = Saved.ContainsKey("v2ray"), ["paired"] = Saved.ContainsKey("ssh")
    };

    public static void Handle(Request r, JsonObject? data = null)
    {
        // Child errors, importer exceptions and untrusted server output never reach the global error logger.
        try
        {
            JsonObject reply;
            lock (Gate)
            {
                reply = data == null ? Status() : Change(r, data);
            }
            r.Reply(200, reply);
        }
        catch (Exception)
        {
            r.Error(400, "network_action_failed");
        }
    }

    static JsonObject Change(Request r, JsonObject data)
    {
        var action = data.Str("action");
        var saved = (JsonObject)Saved.DeepClone();
        switch (action)
        {
            case "install" or "update":
                if ((action == "install") != (Version().Length == 0)) throw new InvalidDataException();
                SingBox.Install(r.Cfg, staged =>
                {
                    var running = child != null;
                    if (running) StopChild();
                    try { SingBox.Replace(staged); knownFile = ""; }
                    finally { if (running) Restart(); }
                });
                break;
            case "host" or "login" or "cancel" or "confirm":
                if (action != "cancel" && Version().Length == 0) throw new InvalidDataException();
                var result = NetworkSsh.Step(action, data, r);
                if (action != "confirm") return result;
                saved["ssh"] = result;
                Save(saved, "ssh");
                break;
            case "save":
                var mode = data.Str("mode");
                if (mode == "v2ray" && data.Str("profile").Trim().Length > 0)
                    saved["v2ray"] = TunnelProfile.Parse(data.Str("profile"));
                Save(saved, mode);
                break;
            case "reset" when Mode != "off":
                if (Mode == "ssh") NetworkSsh.Check(saved.O("ssh"));
                Restart();
                break;
            default: throw new InvalidDataException();
        }
        Audit.Write("network", ("user", r.User), ("action", action), ("mode", Mode));
        return Status();
    }

    static Uri SystemProxy()
    {
        var destination = new Uri(Cfg.Load().Raw.Str("network_probe"));
        var target = HttpClient.DefaultProxy.GetProxy(destination);
        if (target == null || target == destination || target.UserInfo.Length != 0 || target.Port <= 0 ||
            target.Scheme is not ("http" or "https" or "socks5" or "socks4" or "socks4a")) throw new InvalidDataException();
        return target;
    }

    static JsonObject Outbound(JsonObject saved, string mode) => mode == "ssh" ? saved.O("ssh").O("outbound") : saved.O("v2ray");

    static void Save(JsonObject saved, string mode)
    {
        if (mode is "ssh" or "v2ray")
        {
            var outbound = Outbound(saved, mode);
            if (Version().Length == 0 || outbound.Count == 0) throw new InvalidDataException();
            using var check = SingBox.Run(TunnelProfile.Config(outbound, FreePort()), true);
        }
        else if (mode == "system") _ = SystemProxy();
        else if (mode != "off") throw new InvalidDataException();
        saved["mode"] = mode;
        Store.Update(d => { d["network"] = saved; });
        Restart();
    }

    static int FreePort()
    {
        using var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        return ((IPEndPoint)socket.LocalEndpoint).Port;
    }

    static void StopChild()
    {
        if (proxy != null) proxy.Target = null;
        var old = child;
        child = null;
        SingBox.Stop(old);
    }

    static void Restart()
    {
        revision++;
        recovery = new();
        proxy?.Dispose();
        proxy = null;
        address = Mode == "off" ? null : "http://127.0.0.1:0";
        Reconnect();
        Changed.Set();
    }

    static void Reconnect()
    {
        try
        {
            StopChild();
            if (Mode == "off") return;
            proxy ??= new LoopbackProxy();
            address = proxy.Address;
            if (Mode == "system") proxy.Target = SystemProxy();
            else
            {
                var port = FreePort();
                var process = SingBox.Run(TunnelProfile.Config(Outbound(Saved, Mode), port), false);
                child = process;
                process.Exited += (_, _) =>
                {
                    lock (Gate) if (child == process && proxy != null) proxy.Target = null;
                };
                proxy.Target = new Uri($"http://127.0.0.1:{port}");
                process.EnableRaisingEvents = true;
            }
            address = proxy.Address;
        }
        catch (Exception) { /* retry only through the backoff loop */ }
    }

    public static void Start()
    {
        lock (Gate) Restart();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { proxy?.Dispose(); SingBox.Stop(child); };
        new Thread(Watch) { IsBackground = true, Name = "network" }.Start();
    }

    static void Watch()
    {
        while (true)
        {
            if (address == null) { Changed.WaitOne(); continue; }
            Changed.Reset();
            var cfg = Cfg.Load().Raw;
            var interval = (int)Math.Clamp(cfg.Long("network_interval"), 1, 3600);
            int current;
            lock (Gate) { if (address == null) continue; current = revision; }
            var started = Environment.TickCount64;
            var ok = false;
            try
            {
                using var http = new HttpClient(new SocketsHttpHandler { Proxy = new WebProxy(address!), AllowAutoRedirect = false })
                { Timeout = TimeSpan.FromSeconds(Math.Clamp(cfg.Long("network_timeout"), 1, 60)) };
                using var request = new HttpRequestMessage(HttpMethod.Head, new Uri(cfg.Str("network_probe")));
                using var reply = http.Send(request, HttpCompletionOption.ResponseHeadersRead);
                ok = reply.IsSuccessStatusCode;
            }
            catch (Exception) { /* never log the proxy or target */ }
            lock (Gate)
            {
                if (current == revision && recovery.Record(ok, Environment.TickCount64 / 1000d,
                    (int)Math.Clamp(cfg.Long("network_failures"), 1, 100), interval, (int)Math.Clamp(cfg.Long("network_backoff"), interval, 86400)))
                    Reconnect();
            }
            Changed.WaitOne((int)Math.Max(0, started + interval * 1000 - Environment.TickCount64));
        }
    }
}
