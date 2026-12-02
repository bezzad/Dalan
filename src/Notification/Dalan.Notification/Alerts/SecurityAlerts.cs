using System.Globalization;
using System.Net;
using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Dalan.Notification.Push;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dalan.Notification.Alerts;

/// <summary>NTF-15: a push to the owner's devices; when none takes it, an email to the proven address. Never an SMS.</summary>
internal sealed partial class SecurityAlerts(
    WebPushService push,
    IEmailSender email,
    IUserPhones users,
    IAccessLog accessLog,
    IConfiguration configuration,
    IHostApplicationLifetime lifetime,
    ILogger<SecurityAlerts> logger) : ISecurityAlerts
{
    private long _sent;

    public void Send(long userId, SecurityAlert alert)
    {
        // Each alert has its own tag, so a later one never hides an earlier one on the device.
        var tag = string.Create(CultureInfo.InvariantCulture, $"security-{Interlocked.Increment(ref _sent)}");
        var delivered = push.DeliverAsync(userId, new PushNote(alert.Title, alert.Text, alert.Link, tag));
        _ = EmailIfNotPushedAsync(userId, alert, delivered);
    }

    private async Task EmailIfNotPushedAsync(long userId, SecurityAlert alert, Task<int> delivered)
    {
        var stopping = lifetime.ApplicationStopping;
        try
        {
            if (await delivered > 0) return;
            if (await users.EmailAsync(userId, stopping) is not { } address) return;
            var link = alert.Link.StartsWith('/') ? (configuration["Admin:SiteUrl"] ?? "").TrimEnd('/') + alert.Link : alert.Link;
            if (!await email.SendAlertAsync(address, alert.Title, alert.Text, link, stopping)) return;
            // Rule 13: every sent email is recorded; the server asked for it.
            await accessLog.RecordEmailAsync(address, IPAddress.Loopback, 0, stopping);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
        }
#pragma warning disable CA1031 // A failed email must not end the process.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogEmailFailed(exception.GetType().Name);
        }
    }

    [LoggerMessage(LogLevel.Error, "The email of a security alert failed ({Error}).")]
    private partial void LogEmailFailed(string error);
}
