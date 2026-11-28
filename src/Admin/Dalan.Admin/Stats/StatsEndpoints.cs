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

internal sealed record StatsJson(string TimeZone, string Today, IEnumerable<StatsDayJson> Days, StatsDayJson Totals, IEnumerable<TopPageJson> TopPages);

/// <summary>ADM-23 to ADM-25: the client counts its pages; the admin reads the numbers.</summary>
internal static class StatsEndpoints
{
    private const int DefaultDays = 30;

    public static void MapStats(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/views", ViewAsync);
        endpoints.MapGroup("/api/admin").RequireAuthorization().AddEndpointFilter<AdminFilter>().MapGet("/stats", StatsAsync);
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

    private static async Task<IResult> StatsAsync(
        HttpContext http, ViewCounter counter, IUserAdmin users, IBotAdmin bots, ISiteAdmin sites,
        IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options)
    {
        var settings = options.CurrentValue;
        var text = http.Request.Query["days"].ToString();
        var count = DefaultDays;
        if (text.Length > 0 && (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 1 || count > settings.StatsMaxDays))
            return AdminJson.Error(StatusCodes.Status400BadRequest, "bad_days", $"\"days\" must be a whole number from 1 to {settings.StatsMaxDays}.");

        var cancel = http.RequestAborted;
        var zone = counter.Zone();
        var today = counter.Today();
        var first = today.AddDays(1 - count);
        var since = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(first.ToDateTime(TimeOnly.MinValue), zone));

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
