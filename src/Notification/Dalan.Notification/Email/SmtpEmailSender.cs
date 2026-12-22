using System.Net;
using System.Net.Mail;
using Dalan.Notification.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dalan.Notification.Email;

/// <summary>NTF-11: one plain text mail through the SMTP server of the settings. Nothing here logs the password.</summary>
internal sealed partial class SmtpEmailSender(IOptionsMonitor<NotificationOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public bool IsOn => true;

    public Task<bool> SendLoginCodeAsync(string email, string code, CancellationToken cancellationToken) =>
        SendAsync(email, $"Dalan code {code} | کد دالان", $"""
            کد ورود شما به دالان: {code}
            این کد را به هیچ‌کس ندهید.

            Your Dalan login code: {code}
            Do not give this code to anyone.
            """, cancellationToken);

    /// <summary>AUTH-49.</summary>
    public Task<bool> SendVerifyLinkAsync(string email, string link, CancellationToken cancellationToken) =>
        SendAsync(email, "Verify your email | تأیید ایمیل در دالان", $"""
            برای تأیید این ایمیل در حساب دالان، این لینک را باز کنید:
            {link}
            اگر درخواست تأیید ایمیل نداده‌اید، این ایمیل را نادیده بگیرید.

            To verify this email for your Dalan account, open this link:
            {link}
            If you did not ask for this, ignore this email.
            """, cancellationToken);

    /// <summary>NTF-15: the link ends the sessions the alert is about.</summary>
    public Task<bool> SendAlertAsync(string email, string title, string text, string link, CancellationToken cancellationToken) =>
        SendAsync(email, $"{title} | Dalan security alert", $"""
            {title}
            {text}

            اگر این فعالیت را نمی‌شناسید، این لینک را باز کنید تا همه‌ی نشست‌ها بسته شوند:
            {link}

            If this was not you, open this link to end every session:
            {link}
            """, cancellationToken);

    public Task<bool> SendSupportAsync(string email, string? reply, string link, CancellationToken cancellationToken)
    {
        var subject = reply is null ? "Confirm your support email | تأیید ایمیل پشتیبانی" : "Dalan Support replied | پاسخ پشتیبانی دالان";
        var body = reply is null
            ? $"برای مشاهده‌ی گفت‌وگوی پشتیبانی، پیوند زیر را باز کنید. اگر درخواست پشتیبانی نداده‌اید، این ایمیل را نادیده بگیرید.\n\nOpen your support conversation. If you did not ask for support, ignore this email.\n{link}"
            : $"{reply}\n\nادامه‌ی گفت‌وگو در دالان | Continue the conversation\n{link}";
        var settings = options.CurrentValue;
        return SendAsync(email, subject, body, cancellationToken, new MailAddress(settings.SupportFromAddress, "پشتیبانی دالان | Dalan Support"));
    }

    private async Task<bool> SendAsync(string email, string subject, string body, CancellationToken cancellationToken, MailAddress? from = null)
    {
        var smtp = options.CurrentValue.Smtp;
        using var message = new MailMessage(from ?? new MailAddress(smtp.From), new MailAddress(email)) { Subject = subject, Body = body };
        using var client = new SmtpClient(smtp.Host, smtp.Port)
        {
            EnableSsl = smtp.StartTls,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };
        if (smtp.UserName.Length > 0) client.Credentials = new NetworkCredential(smtp.UserName, smtp.Password);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(smtp.TimeoutSeconds));
            await client.SendMailAsync(message, timeout.Token);
            return true;
        }
        catch (Exception exception) when (exception is SmtpException or InvalidOperationException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LogFailed(logger, exception.GetType().Name, (exception as SmtpException)?.StatusCode.ToString() ?? "-");
            return false;
        }
    }

    [LoggerMessage(LogLevel.Error, "The SMTP server did not take the email ({Reason}, status {Status}). Check Notification:Smtp.")]
    private static partial void LogFailed(ILogger logger, string reason, string status);
}
