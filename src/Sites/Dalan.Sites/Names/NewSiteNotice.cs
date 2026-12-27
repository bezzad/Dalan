using System.Globalization;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Dalan.Sites.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dalan.Sites.Names;

/// <summary>
/// SITE-25: each new site name and each new demo goes to every admin's inbox (NTF-12), which pushes it (NTF-13),
/// so the admin can check the site. Persian text with the address inside, as the app is Persian first.
/// A builder gives one notice for a site name, ever: the names are kept in <c>sites.site_notices</c>.
/// </summary>
public sealed partial class NewSiteNotice(IInbox inbox, IUserDirectory users, IDbContextFactory<SitesDb> dbFactory, ILogger<NewSiteNotice> logger)
{
    public Task TellAdminsAsync(long builderId, IReadOnlyList<string> names, SitesOptions settings, CancellationToken cancellationToken) =>
        TellAsync(builderId, async () => [.. (await FirstTimeAsync(builderId, names, cancellationToken))
            .Select(name => $"سایت جدید: {name}.{settings.Domain}")], cancellationToken);

    /// <summary>SITE-25: a new demo link (SITE-18), not a reconnect to a live one.</summary>
    public Task TellDemoAsync(long builderId, string demoId, SitesOptions settings, CancellationToken cancellationToken) =>
        TellAsync(builderId, () => Task.FromResult<IReadOnlyList<string>>([$"دموی جدید: {settings.DemoHost}/{demoId}/"]), cancellationToken);

    /// <summary>The names this builder never gave a notice for, kept from now on. One insert per name, so only one of two claims at once wins.</summary>
    private async Task<List<string>> FirstTimeAsync(long builderId, IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var first = new List<string>();
        foreach (var name in names)
            if (await db.Database.ExecuteSqlAsync(
                    $"INSERT INTO sites.site_notices (owner_user_id, name) VALUES ({builderId}, {name}) ON CONFLICT DO NOTHING",
                    cancellationToken) == 1)
                first.Add(name);
        return first;
    }

    private async Task TellAsync(long builderId, Func<Task<IReadOnlyList<string>>> titles, CancellationToken cancellationToken)
    {
        try
        {
            var admins = await users.AdminIdsAsync(cancellationToken);
            if (admins.Count == 0) return;
            var builder = (await users.FindAsync(builderId, cancellationToken))?.DisplayName ?? "?";
            var text = string.Create(CultureInfo.InvariantCulture, $"توسعه‌دهنده: {builder} (شناسه {builderId})");
            var link = string.Create(CultureInfo.InvariantCulture, $"/dashboard/admin/users/{builderId}");
            foreach (var title in await titles())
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
