using System.Collections.Concurrent;
using Dalan.Notification.Contracts;
using Microsoft.Extensions.Logging;

namespace Dalan.Testing;

/// <summary>Stands in for the SMS provider: it keeps what would have been sent.</summary>
public sealed class FakeSmsSender : ISmsSender
{
    private readonly ConcurrentQueue<(string Phone, string Code)> _sent = new();

    /// <summary>Set to true to play a provider that is down.</summary>
    public bool Fails { get; set; }

    public IReadOnlyList<(string Phone, string Code)> Sent => [.. _sent];

    /// <summary>AUTH-67: set to false to play a server with no SMS provider.</summary>
    public bool IsOn { get; set; } = true;

    public Task<bool> SendLoginCodeAsync(string phone, string code, CancellationToken cancellationToken)
    {
        if (Fails) return Task.FromResult(false);
        _sent.Enqueue((phone, code));
        return Task.FromResult(true);
    }

    private readonly ConcurrentQueue<(string Phone, string Text)> _notices = new();

    /// <summary>NTF-13: the notice texts that would have been sent.</summary>
    public IReadOnlyList<(string Phone, string Text)> Notices => [.. _notices];

    private int _noticeTries;

    /// <summary>NTF-13: notice sends asked for, sent or not.</summary>
    public int NoticeTries => Volatile.Read(ref _noticeTries);

    public Task<bool> SendNoticeAsync(string phone, string text, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _noticeTries);
        if (Fails) return Task.FromResult(false);
        _notices.Enqueue((phone, text));
        return Task.FromResult(true);
    }
}

/// <summary>Stands in for the email provider: it keeps what would have been sent.</summary>
public sealed class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<(string Email, string Code)> _sent = new();

    /// <summary>Set to true to play a provider that is down.</summary>
    public bool Fails { get; set; }

    /// <summary>AUTH-67: set to false to play a server with email login off.</summary>
    public bool IsOn { get; set; } = true;

    public IReadOnlyList<(string Email, string Code)> Sent => [.. _sent];

    public Task<bool> SendLoginCodeAsync(string email, string code, CancellationToken cancellationToken)
    {
        if (Fails) return Task.FromResult(false);
        _sent.Enqueue((email, code));
        return Task.FromResult(true);
    }

    private readonly ConcurrentQueue<(string Email, string Link)> _links = new();

    /// <summary>AUTH-49: the proof links sent, oldest first.</summary>
    public IReadOnlyList<(string Email, string Link)> Links => [.. _links];

    public Task<bool> SendVerifyLinkAsync(string email, string link, CancellationToken cancellationToken)
    {
        if (Fails) return Task.FromResult(false);
        _links.Enqueue((email, link));
        return Task.FromResult(true);
    }

    public Task<bool> SendSupportAsync(string email, string? reply, string link, CancellationToken cancellationToken)
    {
        if (Fails) return Task.FromResult(false);
        if (reply is null) _links.Enqueue((email, link));
        else _supportReplies.Enqueue((email, reply, link));
        return Task.FromResult(true);
    }

    private readonly ConcurrentQueue<(string Email, string Text, string Link)> _supportReplies = new();
    public IReadOnlyList<(string Email, string Text, string Link)> SupportReplies => [.. _supportReplies];

    private readonly ConcurrentQueue<(string Email, string Title, string Link)> _alerts = new();

    /// <summary>NTF-15: the security alerts sent by email, oldest first.</summary>
    public IReadOnlyList<(string Email, string Title, string Link)> Alerts => [.. _alerts];

    public Task<bool> SendAlertAsync(string email, string title, string text, string link, CancellationToken cancellationToken)
    {
        if (Fails) return Task.FromResult(false);
        _alerts.Enqueue((email, title, link));
        return Task.FromResult(true);
    }
}

/// <summary>Keeps every log line of the server, so a test can read them.</summary>
public sealed class LogCollector : ILoggerProvider
{
    private readonly ConcurrentQueue<(LogLevel Level, string Text)> _lines = new();

    public IReadOnlyList<(LogLevel Level, string Text)> Lines => [.. _lines];

    public ILogger CreateLogger(string categoryName) => new Collector(_lines);

    public void Dispose()
    {
    }

    private sealed class Collector(ConcurrentQueue<(LogLevel, string)> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            lines.Enqueue((logLevel, $"{formatter(state, exception)} {exception}"));
    }
}
