using System.Globalization;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Microsoft.Extensions.Logging;

namespace Dalan.Sites.Names;

/// <summary>
/// SITE-25: each new site name and each new demo goes to every admin's inbox (NTF-12), which pushes it (NTF-13),
/// so the admin can check the site. Persian text with the address inside, as the app is Persian first.
/// </summary>
public sealed partial class NewSiteNotice(IInbox inbox, IUserDirectory users, ILogger<NewSiteNotice> logger)
{
    public Task TellAdminsAsync(long builderId, IReadOnlyList<string> names, SitesOptions settings, CancellationToken cancellationToken) =>
        TellAsync(builderId, [.. names.Select(name => $"سایت جدید: {name}.{settings.Domain}")], cancellationToken);

    /// <summary>SITE-25: a new demo link (SITE-18), not a reconnect to a live one.</summary>
    public Task TellDemoAsync(long builderId, string demoId, SitesOptions settings, CancellationToken cancellationToken) =>
        TellAsync(builderId, [$"دموی جدید: {settings.DemoHost}/{demoId}/"], cancellationToken);

    private async Task TellAsync(long builderId, IReadOnlyList<string> titles, CancellationToken cancellationToken)
    {
        try
        {
            var admins = await users.AdminIdsAsync(cancellationToken);
            if (admins.Count == 0) return;
            var builder = (await users.FindAsync(builderId, cancellationToken))?.DisplayName ?? "?";
            var text = string.Create(CultureInfo.InvariantCulture, $"توسعه‌دهنده: {builder} (شناسه {builderId})");
            var link = string.Create(CultureInfo.InvariantCulture, $"/dashboard/admin/users/{builderId}");
            foreach (var title in titles)
            foreach (var admin in admins)
                await inbox.AddAsync(admin, title, text, link, cancellationToken);
        }
#pragma warning disable CA1031 // The site is made; a notice that failed must not fail the builder's call.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogFailed(exception.GetType().Name);
        }
    }

    [LoggerMessage(LogLevel.Error, "The admins could not be told of a new site ({Error}).")]
    private partial void LogFailed(string error);
}
