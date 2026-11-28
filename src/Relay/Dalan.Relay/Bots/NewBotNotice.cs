using System.Globalization;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Microsoft.Extensions.Logging;

namespace Dalan.Relay.Bots;

/// <summary>
/// REL-59: each new bot goes to every admin's inbox (NTF-12), which pushes it (NTF-13), so the admin can check the bot.
/// Persian text, as the app is Persian first.
/// </summary>
public sealed partial class NewBotNotice(IInbox inbox, IUserDirectory users, ILogger<NewBotNotice> logger)
{
    public async Task TellAdminsAsync(long builderId, long botId, string username, string name, CancellationToken cancellationToken)
    {
        try
        {
            var admins = await users.AdminIdsAsync(cancellationToken);
            if (admins.Count == 0) return;
            var builder = (await users.FindAsync(builderId, cancellationToken))?.DisplayName ?? "?";
            var text = string.Create(CultureInfo.InvariantCulture, $"نام: {name} · توسعه‌دهنده: {builder} (شناسه {builderId})");
            var link = string.Create(CultureInfo.InvariantCulture, $"/dashboard/admin/bots/{botId}");
            foreach (var admin in admins)
                await inbox.AddAsync(admin, $"بات جدید: @{username}", text, link, cancellationToken);
        }
#pragma warning disable CA1031 // The bot is made; a notice that failed must not fail the builder's call.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogFailed(exception.GetType().Name);
        }
    }

    [LoggerMessage(LogLevel.Error, "The admins could not be told of a new bot ({Error}).")]
    private partial void LogFailed(string error);
}
