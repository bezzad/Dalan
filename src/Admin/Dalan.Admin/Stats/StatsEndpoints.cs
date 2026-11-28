using System.Globalization;
using Dalan.Admin.AdminApi;
using Dalan.Admin.Data;
using Dalan.Identity.Contracts;
using Dalan.Relay.Contracts;
using Dalan.Sites.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.Stats;

internal sealed record ViewRequest(string? Path);

/// <summary>ADM-25: the numbers of one day, or of all time.</summary>
internal sealed record StatsDayJson(string? Day, int Views, int Visitors, int Users, int Bots, int Sites, int Demos);

internal sealed record TopPageJson(string Path, int Views);

internal sealed record FunnelStepJson(string Step, int Users);

/// <summary>ADM-26, ADM-27. <c>Stuck</c> is null unless a step was asked for.</summary>
internal sealed record FunnelJson(IEnumerable<FunnelStepJson> Steps, IEnumerable<UserJson>? Stuck);

internal sealed record StatsJson(string TimeZone, string Today, IEnumerable<StatsDayJson> Days, StatsDayJson Totals, IEnumerable<TopPageJson> TopPages);

/// <summary>ADM-23 to ADM-25: the client counts its pages; the admin reads the numbers.</summary>
internal static class StatsEndpoints
{
    private const int DefaultDays = 30;

    public static void MapStats(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/views", ViewAsync);
        var admin = endpoints.MapGroup("/api/admin").RequireAuthorization().AddEndpointFilter<AdminFilter>();
        admin.MapGet("/stats", StatsAsync);
        admin.MapGet("/funnel", FunnelAsync);
    }

    /// <summary>ADM-23, ADM-24: no session is read and nothing about the caller is kept, so there is no access log row.</summary>
    private static async Task<IResult> ViewAsync(HttpContext http, ViewCounter counter)
    {
        var request = await AdminJson.ReadAsync<ViewRequest>(http);
        if (counter.Clean(request?.Path) is not { } path)
            return AdminJson.Error(StatusCodes.Status400BadRequest, "bad_path",
                """Send JSON like {"path": "/guide"}: a short path of a-z, 0-9 and / @ . _ : - that starts with /.""");
        await counter.CountAsync(path, http.Connection.RemoteIpAddress, http.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>The "days" of the query (ADM-25), or null when it is not a whole number in range.</summary>
    private static int? Days(HttpContext http, AdminOptions settings)
    {
        var text = http.Request.Query["days"].ToString();
        if (text.Length == 0) return DefaultDays;
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count >= 1 && count <= settings.StatsMaxDays
            ? count : null;
    }

    private static IResult BadDays(AdminOptions settings) =>
        AdminJson.Error(StatusCodes.Status400BadRequest, "bad_days", $"\"days\" must be a whole number from 1 to {settings.StatsMaxDays}.");

    /// <summary>The first day of a range of <paramref name="count"/> days that ends today, and its start as a time.</summary>
    private static (DateOnly First, DateTimeOffset Since) Range(ViewCounter counter, int count)
    {
        var zone = counter.Zone();
        var first = counter.Today().AddDays(1 - count);
        return (first, new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(first.ToDateTime(TimeOnly.MinValue), zone)));
    }

    /// <summary>ADM-26: the steps in order; a user is counted in each step they reached.</summary>
    internal static readonly string[] Steps = ["joined", "asked", "builder", "made", "connected", "used"];

    private static async Task<IResult> FunnelAsync(
        HttpContext http, ViewCounter counter, IUserAdmin users, IBotAdmin bots, ISiteAdmin sites, IOptionsMonitor<AdminOptions> options)
    {
        var settings = options.CurrentValue;
        if (Days(http, settings) is not { } count) return BadDays(settings);
        var asked = http.Request.Query["step"].ToString();
        var stuckAt = asked.Length == 0 ? -1 : Array.IndexOf(Steps, asked);
        if (asked.Length > 0 && (stuckAt < 0 || stuckAt == Steps.Length - 1))
            return AdminJson.Error(StatusCodes.Status400BadRequest, "bad_step",
                $"\"step\" must be one of {string.Join(", ", Steps[..^1])}: the users who reached it but not the next.");

        var cancel = http.RequestAborted;
        var joined = await users.JoinedSinceAsync(Range(counter, count).Since, cancel);
        var ids = joined.Select(u => u.Id).ToList();
        var botProgress = await bots.ProgressAsync(ids, cancel);
        var siteProgress = await sites.ProgressAsync(ids, cancel);
        Func<NewUser, bool>[] reached =
        [
            _ => true,
            u => u.Builder != BuilderState.None,
            u => u.Builder == BuilderState.Approved,
            u => botProgress.Made.Contains(u.Id) || siteProgress.Made.Contains(u.Id),
            u => botProgress.Connected.Contains(u.Id) || siteProgress.Connected.Contains(u.Id),
            u => botProgress.Used.Contains(u.Id),
        ];
        var steps = Steps.Select((step, index) => new FunnelStepJson(step, joined.Count(reached[index]))).ToList();
        if (stuckAt < 0) return AdminJson.Ok(new FunnelJson(steps, null));

        var stuckIds = joined.Where(u => reached[stuckAt](u) && !reached[stuckAt + 1](u))
            .OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id).Take(settings.PageSize).Select(u => u.Id).ToList();
        var stuck = await users.FindAsync(stuckIds, cancel);
        return AdminJson.Ok(new FunnelJson(steps, await AdminEndpoints.WithBotsAsync(stuck, bots, cancel)));
    }

    private static async Task<IResult> StatsAsync(
        HttpContext http, ViewCounter counter, IUserAdmin users, IBotAdmin bots, ISiteAdmin sites,
        IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options)
    {
        var settings = options.CurrentValue;
        if (Days(http, settings) is not { } count) return BadDays(settings);

        var cancel = http.RequestAborted;
        var zone = counter.Zone();
        var today = counter.Today();
        var (first, since) = Range(counter, count);

        var newUsers = await users.CreatedPerDayAsync(since, zone.Id, cancel);
        var newBots = await bots.CreatedPerDayAsync(since, zone.Id, cancel);
        var newSites = await sites.CreatedPerDayAsync(since, zone.Id, cancel);
        var userCounts = await users.CountAsync(since, cancel);
        var botCounts = await bots.CountAsync(cancel);
        var siteCounts = await sites.CountAsync(cancel);

        await using var db = await dbFactory.CreateDbContextAsync(cancel);
        var views = await db.PageViews.Where(v => v.Day >= first).GroupBy(v => v.Day)
            .Select(g => new { Day = g.Key, Views = g.Sum(v => v.Views) }).ToDictionaryAsync(v => v.Day, v => v.Views, cancel);
        var visitors = await db.SiteDays.Where(d => d.Day >= first).ToDictionaryAsync(d => d.Day, d => d.Visitors, cancel);
        var top = await db.PageViews.Where(v => v.Day >= first).GroupBy(v => v.Path)
            .Select(g => new { Path = g.Key, Views = g.Sum(v => v.Views) })
            .OrderByDescending(p => p.Views).ThenBy(p => p.Path).Take(settings.StatsTopPages)
            .Select(p => new TopPageJson(p.Path, p.Views)).ToListAsync(cancel);
        var allViews = await db.PageViews.SumAsync(v => (int?)v.Views, cancel) ?? 0;
        var allVisitors = await db.SiteDays.SumAsync(d => (int?)d.Visitors, cancel) ?? 0;

        var days = Enumerable.Range(0, count).Select(first.AddDays).Select(day => new StatsDayJson(
            Day(day), views.GetValueOrDefault(day), visitors.GetValueOrDefault(day), newUsers.GetValueOrDefault(day),
            newBots.GetValueOrDefault(day), newSites.Sites.GetValueOrDefault(day), newSites.Demos.GetValueOrDefault(day)));
        var totals = new StatsDayJson(null, allViews, allVisitors, userCounts.Users, botCounts.Bots, siteCounts.Sites, siteCounts.Demos);
        return AdminJson.Ok(new StatsJson(zone.Id, Day(today), [.. days], totals, top));
    }

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
