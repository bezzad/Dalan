using System.Globalization;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.Contact;

/// <summary>
/// ADM-34: each contact message goes to every admin's inbox (NTF-12), which pushes it or sends an SMS (NTF-13), so the admin
/// knows at once who wrote. Persian text, as the app is Persian first.
/// </summary>
internal sealed partial class ContactNotice(
    IInbox inbox, IUserDirectory users, IOptionsMonitor<AdminOptions> options, ILogger<ContactNotice> logger)
{
    public async Task TellAdminsAsync(long? userId, string email, string message, CancellationToken cancellationToken)
    {
        try
        {
            var admins = await users.AdminIdsAsync(cancellationToken);
            if (admins.Count == 0) return;
            var who = "مهمان";
            if (userId is { } id)
            {
                var name = (await users.FindAsync(id, cancellationToken))?.DisplayName ?? "?";
                who = string.Create(CultureInfo.InvariantCulture, $"کاربر: {name} (شناسه {id})");
            }
            var length = Math.Max(1, options.CurrentValue.ContactNoticeLength);
            var start = message.Length > length ? $"{message[..length]}…" : message;
            foreach (var admin in admins)
                await inbox.AddAsync(admin, $"پیام تماس جدید: {email}", $"{who} · {start}", "/dashboard/admin/messages", cancellationToken);
        }
#pragma warning disable CA1031 // The message is kept; a notice that failed must not fail the sender's call.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogFailed(exception.GetType().Name);
        }
    }

    [LoggerMessage(LogLevel.Error, "The admins could not be told of a contact message ({Error}).")]
    private partial void LogFailed(string error);
}
