using Dalan.Sites.Contracts;
using Dalan.Sites.Data;
using Dalan.Sites.Tunnel;
using Microsoft.EntityFrameworkCore;

namespace Dalan.Sites.Names;

/// <summary>What the admin door asks of Sites (ADM-19, ADM-25).</summary>
internal sealed class SiteAdmin(TunnelHub hub, IDbContextFactory<SitesDb> dbFactory) : ISiteAdmin
{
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
}
