using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Dalan.Admin.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.Stats;

/// <summary>
/// ADM-23, ADM-24: counts page views and daily visitors, and keeps nothing about the caller.
/// A seen address is known only by an HMAC whose key is random, lives in memory and is new each day; after a restart a
/// day's visitors may be counted again, never fewer. With several instances each has its own key, the same way.
/// </summary>
public sealed partial class ViewCounter(IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options, TimeProvider time)
{
    /// <summary>Counted in place of a new path when the day has too many (ADM-23).</summary>
    public const string Other = "/other";

    private readonly Lock _lock = new();
    private DateOnly _day;
    private byte[] _key = [];
    private HashSet<string> _seen = [];

    [GeneratedRegex("^/[a-z0-9/@._:-]*$")]
    private static partial Regex PathPattern();

    /// <summary>The lower case path, or null when it may not be counted.</summary>
    public string? Clean(string? path)
    {
        if (path is null || path.Length > options.CurrentValue.PagePathMaxLength) return null;
#pragma warning disable CA1308 // Paths are lower case, like the client sends them (CLI-113).
        path = path.ToLowerInvariant();
#pragma warning restore CA1308
        return PathPattern().IsMatch(path) ? path : null;
    }

    /// <summary>Today in the statistics time zone (ADM-25).</summary>
    public DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), Zone()).DateTime);

    /// <summary>A name the system does not know falls back to UTC, so a typo in the setting never stops the counting.</summary>
    public TimeZoneInfo Zone() =>
        TimeZoneInfo.TryFindSystemTimeZoneById(options.CurrentValue.StatsTimeZone, out var zone) ? zone : TimeZoneInfo.Utc;

    /// <summary>Adds one view of <paramref name="path"/> (already clean), and one visitor when the address is new today.</summary>
    public async Task CountAsync(string path, IPAddress? address, CancellationToken cancellationToken)
    {
        var day = Today();
        var newVisitor = address is not null && FirstToday(day, address);
        var maxPaths = options.CurrentValue.PagePathsPerDay;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // One statement per number, so two views at once both count. A new path past the day's limit counts as /other.
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO admin.page_views (day, path, views)
            SELECT {day}, CASE WHEN EXISTS (SELECT 1 FROM admin.page_views WHERE day = {day} AND path = {path})
                                 OR (SELECT count(*) FROM admin.page_views WHERE day = {day}) < {maxPaths}
                               THEN {path} ELSE {Other} END, 1
            ON CONFLICT (day, path) DO UPDATE SET views = page_views.views + 1
            """, cancellationToken);
        if (newVisitor)
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO admin.site_days (day, visitors) VALUES ({day}, 1)
                ON CONFLICT (day) DO UPDATE SET visitors = site_days.visitors + 1
                """, cancellationToken);
        }
    }

    private bool FirstToday(DateOnly day, IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        lock (_lock)
        {
            if (day != _day)
            {
                // A new day forgets every address and the key that hid them.
                _day = day;
                _key = RandomNumberGenerator.GetBytes(32);
                _seen = [];
            }
            return _seen.Add(Convert.ToBase64String(HMACSHA256.HashData(_key, address.GetAddressBytes())));
        }
    }
}
