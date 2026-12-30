using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;

namespace Dalan.Relay.Tests;

/// <summary>
/// The other side of Relay:IconConverterSocket (SEC-18, SEC-19) in a test: a Unix socket that takes one file for each connection.
/// <see cref="Real"/> runs the command of deploy/dalan-icon@.service, as systemd does; <see cref="Fake"/> gives what the test says.
/// </summary>
public sealed class IconConverterServer : IAsyncDisposable
{
    /// <summary>What the unit gives a file (RuntimeMaxSec).</summary>
    private static readonly TimeSpan UnitTime = TimeSpan.FromSeconds(5);

    private readonly Socket _listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _files = new(0);
    private readonly Func<byte[], Stream, CancellationToken, Task> _answer;
    private readonly Task _accepting;
    private int _calls;
    private int _running;
    private int _most;

    private IconConverterServer(Func<byte[], Stream, CancellationToken, Task>? answer)
    {
        _answer = answer ?? DrawAsync;
        _listener.Bind(new UnixDomainSocketEndPoint(SocketPath));
        _listener.Listen();
        _accepting = AcceptAsync();
    }

    /// <summary>In the temporary folder and short: a socket's path has at most 107 characters.</summary>
    public string SocketPath { get; } = Path.Combine(Path.GetTempPath(), $"dalan-icon-{Guid.NewGuid():N}.sock");

    /// <summary>The files that came.</summary>
    public int Calls => Volatile.Read(ref _calls);

    /// <summary>The most files that were here at the same time.</summary>
    public int MostAtOnce => Volatile.Read(ref _most);

    /// <summary>Why the real program did not run, for the message of a failed test.</summary>
    public string? Failure { get; private set; }

    public static IconConverterServer Real() => new(null);

    public static IconConverterServer Fake(Func<byte[], Stream, CancellationToken, Task> answer) => new(answer);

    /// <summary>Gives this picture for every file.</summary>
    public static IconConverterServer Fake(byte[] png) => new((_, socket, cancel) => socket.WriteAsync(png, cancel).AsTask());

    /// <summary>A good answer at once: a green square of the start size.</summary>
    public static IconConverterServer Fake() => Fake(TestPng.Solid(128, 128, (0x0b, 0x7a, 0x61, 255)));

    /// <summary>Completes when one more whole file has come.</summary>
    public async Task FileCameAsync() =>
        Assert.True(await _files.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken), "no file came to the converter");

    private async Task AcceptAsync()
    {
        try
        {
            while (true) _ = ServeAsync(await _listener.AcceptAsync(_stop.Token));
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // The test is over.
        }
    }

    private async Task ServeAsync(Socket socket)
    {
        await using var stream = new NetworkStream(socket, ownsSocket: true);
        var running = Interlocked.Increment(ref _running);
        for (var most = MostAtOnce; running > most; most = MostAtOnce) Interlocked.CompareExchange(ref _most, running, most);
        try
        {
            using var file = new MemoryStream();
            await stream.CopyToAsync(file, _stop.Token);
            Interlocked.Increment(ref _calls);
            _files.Release();
            await _answer(file.ToArray(), stream, _stop.Token);
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // Dalan closed the connection, or the test is over.
        }
        finally
        {
            // Before the connection ends: the next file starts only after that.
            Interlocked.Decrement(ref _running);
        }
    }

    private async Task DrawAsync(byte[] file, Stream socket, CancellationToken cancellationToken)
    {
        var command = Command();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(UnitTime);
        Process process;
        try
        {
            process = Process.Start(new ProcessStartInfo(command[0], command[1..]) { RedirectStandardInput = true, RedirectStandardOutput = true })!;
        }
        catch (Win32Exception exception)
        {
            Failure = $"{command[0]} does not run ({exception.Message}): install librsvg2-bin";
            return;
        }

        using (process)
        {
            try
            {
                await process.StandardInput.BaseStream.WriteAsync(file, limit.Token);
                process.StandardInput.Close();
                await process.StandardOutput.BaseStream.CopyToAsync(socket, limit.Token);
                await process.WaitForExitAsync(limit.Token);
            }
            finally
            {
                if (!process.HasExited) process.Kill();
            }
        }
    }

    /// <summary>The words of ExecStart, so the tests and the server never use two commands.</summary>
    private static string[] Command()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Dalan.slnx"))) folder = folder.Parent;
        var unit = Path.Combine(folder?.FullName ?? throw new InvalidOperationException("Dalan.slnx not found."), "deploy", "dalan-icon@.service");
        return File.ReadLines(unit).Single(line => line.StartsWith("ExecStart=", StringComparison.Ordinal))["ExecStart=".Length..].Split(' ');
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _accepting;
        _listener.Dispose();
        _stop.Dispose();
        _files.Dispose();
        File.Delete(SocketPath);
    }
}
