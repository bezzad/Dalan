using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dalan.Sites.Domains;

/// <summary>
/// SITE-50: the owner hears in the inbox (NTF-12) when an own domain stops. Persian text, as the app is Persian first, with
/// a link to the app's page.
/// </summary>
internal sealed partial class DomainNotice(IInbox inbox, ILogger<DomainNotice> logger)
{
    public Task StoppedAsync(DomainRow row, string? error, CancellationToken cancellationToken) =>
        TellAsync(row, error switch
        {
            "txt_missing" => "رکورد TXT آن دیگر پیدا نمی‌شود.",
            "txt_wrong" => "مقدار رکورد TXT آن درست نیست.",
            "points_missing" => "دامنه دیگر به هیچ نشانی اشاره نمی‌کند.",
            "points_other_site" => "دامنه به سایت دیگری در دالان اشاره می‌کند.",
            _ => "دامنه دیگر به دالان اشاره نمی‌کند (شاید CDN یا پروکسی روشن است).",
        } + " رکوردها را درست کنید و دوباره «بررسی» را بزنید.", cancellationToken);

    public Task SiteDeletedAsync(DomainRow row, CancellationToken cancellationToken) =>
        TellAsync(row, $"سایت {row.SiteName} حذف شد، پس این دامنه هم برداشته شد.", cancellationToken);

    private async Task TellAsync(DomainRow row, string text, CancellationToken cancellationToken)
    {
        try
        {
            await inbox.AddAsync(row.OwnerUserId, $"دامنه‌ی {row.Host} از کار افتاد", text, $"/dashboard/apps/{row.SiteName}", cancellationToken);
        }
#pragma warning disable CA1031 // The domain has stopped; a notice that failed must not stop the work.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogFailed(exception.GetType().Name);
        }
    }

    [LoggerMessage(LogLevel.Error, "The owner could not be told that an own domain stopped ({Error}).")]
    private partial void LogFailed(string error);
}

/// <summary>
/// SITE-50: every 10 minutes, the active hosts not checked for <see cref="SitesOptions.CustomDomainRecheckHours"/> are checked
/// again (TXT and pointer). A definite no stops the host and tells its owner; a DNS error waits for the next round.
/// </summary>
internal sealed partial class DomainRecheck(
    CustomDomains store, DomainNotice notice, IAuditLog audit, Microsoft.Extensions.Options.IOptionsMonitor<SitesOptions> options,
    TimeProvider time, ILogger<DomainRecheck> logger) : BackgroundService
{
    private static readonly TimeSpan Round = TimeSpan.FromMinutes(10);

    public async Task RecheckOnceAsync(CancellationToken cancellationToken)
    {
        await store.LoadAsync(cancellationToken);
        if (!options.CurrentValue.CustomDomainsEnabled) return;
        foreach (var row in await store.DueAsync(cancellationToken))
        {
            var (check, _, _, stopped) = await store.CheckAsync(row, certificate: false, cancellationToken);
            if (!stopped) continue;
            await audit.RecordAsync(row.OwnerUserId, "site.domain.stop", $"site {row.SiteName}", $"{row.Host} {check.Error} recheck", cancellationToken);
            await notice.StoppedAsync(row, check.Error, cancellationToken);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (true)
            {
                await Task.Delay(Round, time, stoppingToken);
                try
                {
                    await RecheckOnceAsync(stoppingToken);
                }
#pragma warning disable CA1031 // The next round tries again.
                catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
                {
                    LogFailed(exception.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    [LoggerMessage(LogLevel.Warning, "Checking own domains again failed ({Error}); the next round tries again.")]
    private partial void LogFailed(string error);
}
