using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dalan.Relay.ButtonIcons;

internal sealed class IconException(string code, string message) : Exception(message)
{
    internal string Code { get; } = code;
}

/// <summary>SEC-19. One admission limit per process, including file validation, with independent deadlines for queue and I/O.</summary>
internal sealed partial class IconConverter(TimeProvider time, IOptionsMonitor<RelayOptions> options, ILogger<IconConverter> logger)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<long, Queue<DateTimeOffset>> _uploads = [];
    private DateTimeOffset _cleanup;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _running;

    public TimeSpan? CheckUpload(long user, int limit)
    {
        lock (_gate)
        {
            var now = time.GetUtcNow();
            var cutoff = now.AddHours(-1);
            if (now >= _cleanup)
            {
                foreach (var (id, queue) in _uploads)
                {
                    while (queue.TryPeek(out var first) && first <= cutoff) queue.Dequeue();
                    if (queue.Count == 0) _uploads.Remove(id);
                }
                _cleanup = now.AddHours(1);
            }
            if (!_uploads.TryGetValue(user, out var dates)) _uploads[user] = dates = new();
            while (dates.TryPeek(out var date) && date <= cutoff) dates.Dequeue();
            if (dates.Count >= limit) return dates.Peek() - cutoff;
            dates.Enqueue(now);
            return null;
        }
    }

    private async Task EnterAsync(TimeSpan timeout, CancellationToken cancel)
    {
        var start = time.GetTimestamp();
        while (true)
        {
            Task signal;
            TimeSpan remaining;
            lock (_gate)
            {
                remaining = timeout - time.GetElapsedTime(start);
                if (remaining <= TimeSpan.Zero) throw Unavailable();
                if (_running < options.CurrentValue.ButtonIconConversions)
                {
                    _running++;
                    return;
                }
                signal = _changed.Task;
            }
            try { await signal.WaitAsync(remaining, time, cancel); }
            catch (TimeoutException) { throw Unavailable(); }
        }
    }

    public async Task<byte[]> DrawAsync(byte[] input, RelayOptions limits, CancellationToken cancel)
    {
        var timeout = TimeSpan.FromSeconds(limits.ButtonIconConvertSeconds);
        await EnterAsync(timeout, cancel);
        try
        {
            using var timer = new CancellationTokenSource(timeout, time);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(timer.Token, cancel);
            var token = deadline.Token;
            var size = limits.ButtonIconPixels;
            var drawing = IconFile.Rewrite(input, limits, token);
            if (string.IsNullOrWhiteSpace(limits.IconConverterSocket)) throw Unavailable();
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                await socket.ConnectAsync(new UnixDomainSocketEndPoint(limits.IconConverterSocket), token);
            }
            catch (Exception e) when (e is SocketException or ArgumentException) { throw Unavailable(); }

            await using var stream = new NetworkStream(socket);
            await stream.WriteAsync(drawing, token);
            socket.Shutdown(SocketShutdown.Send);
            var png = await ButtonIconEndpoints.ReadAsync(stream, (size * size * 4) + (64 * 1024), token);
            if (png is null || !IconPng.IsOutput(png, size, token)) throw NotDrawn();
            return png;
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw NotDrawn(); }
        catch (Exception e) when (e is IOException or SocketException) { throw NotDrawn(); }
        finally
        {
            lock (_gate)
            {
                _running--;
                _changed.TrySetResult();
                _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }
    }

    private static IconException NotDrawn() => new("icon_not_drawn", "Could not draw this icon. Try a simpler image.");

    private IconException Unavailable()
    {
        LogUnavailable(logger);
        return new("icon_converter_unavailable", "The icon converter is unavailable. Try again later.");
    }

    [LoggerMessage(LogLevel.Warning, "Button icon converter unavailable or busy.")]
    private static partial void LogUnavailable(ILogger logger);
}
