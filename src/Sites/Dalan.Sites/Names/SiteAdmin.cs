using Dalan.Sites.Contracts;
using Dalan.Sites.Data;
using Dalan.Sites.Tunnel;
using Dalan.Sites.Updates;
using Microsoft.EntityFrameworkCore;

namespace Dalan.Sites.Names;

/// <summary>What the admin door asks of Sites (ADM-19, ADM-25, ADM-30, ADM-31).</summary>
internal sealed class SiteAdmin(TunnelHub hub, IDbContextFactory<SitesDb> dbFactory, AgentReports reports) : ISiteAdmin
{
    public Task<IReadOnlyList<AgentUpdateStats>> AgentUpdatesAsync(CancellationToken cancellationToken) => reports.StatsAsync(cancellationToken);

    public Task<bool> ResumeAgentVersionAsync(string version, CancellationToken cancellationToken) => reports.ResumeAsync(version, cancellationToken);

    public Task<bool> MakeAgentVersionPublicAsync(string version, CancellationToken cancellationToken) => reports.MakePublicAsync(version, cancellationToken);

    public int CountOnline() => hub.CountOnline();

    public async Task<SiteCounts> CountAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return new SiteCounts(await db.Sites.CountAsync(cancellationToken), await db.Demos.CountAsync(cancellationToken));
    }

    public async Task<SitesPerDay> CreatedPerDayAsync(DateTimeOffset since, string timeZone, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var sites = await db.Sites.Where(s => s.CreatedAt >= since)
            .GroupBy(s => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(s.CreatedAt.UtcDateTime, timeZone).Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => DateOnly.FromDateTime(g.Day), g => g.Count, cancellationToken);
        var demos = await db.Demos.Where(d => d.CreatedAt >= since)
            .GroupBy(d => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(d.CreatedAt.UtcDateTime, timeZone).Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => DateOnly.FromDateTime(g.Day), g => g.Count, cancellationToken);
        return new SitesPerDay(sites, demos);
    }

    public async Task<SiteProgress> ProgressAsync(IReadOnlyCollection<long> userIds, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var sites = db.Sites.AsNoTracking().Where(s => userIds.Contains(s.OwnerUserId));
        var siteOwners = await sites.Select(s => s.OwnerUserId).Distinct().ToListAsync(cancellationToken);
        var connected = await sites.Where(s => s.ConnectedAt != null).Select(s => s.OwnerUserId).Distinct().ToListAsync(cancellationToken);
        var demoOwners = await db.Demos.AsNoTracking().Where(d => userIds.Contains(d.OwnerUserId))
            .Select(d => d.OwnerUserId).Distinct().ToListAsync(cancellationToken);
        return new SiteProgress(siteOwners.Concat(demoOwners).ToHashSet(), connected.Concat(demoOwners).ToHashSet());
    }
}
