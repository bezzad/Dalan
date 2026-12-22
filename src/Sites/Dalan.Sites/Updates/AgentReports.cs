using System.Globalization;
using System.Text.RegularExpressions;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Dalan.Sites.Contracts;
using Dalan.Sites.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Updates;

internal sealed record AgentReportCounts(int Tries, int Failures);

internal sealed record AgentStatsRow(string Version, string Channel, int Tries, int Successes, bool Halted, bool Public);

/// <summary>AGT-28: one update try, as the agent posts it. Only these six fields are kept (ADM-30).</summary>
internal sealed record AgentReport(string? AgentVersion, string? FromVersion, string? Os, string? Arch, string? Channel, string? Result);

/// <summary>
/// ADM-30: saves the reports and counts them per version and channel. ADM-31: a version with too many failed tries is no
/// longer offered (SITE-43) until an admin starts it again; the admins hear of it in their inbox (NTF-12).
/// </summary>
internal sealed partial class AgentReports(
    IDbContextFactory<SitesDb> dbFactory, IInbox inbox, IUserDirectory users, IOptionsMonitor<SitesOptions> options, TimeProvider time)
{
    private static readonly string[] Systems = ["linux", "macos", "windows"];
    private static readonly string[] Architectures = ["x64", "arm64"];
    private static readonly string[] Channels = ["stable", "beta"];
    private static readonly string[] Results = ["success", "failure", "rollback", "blocked"];

    [GeneratedRegex(@"^\d{1,6}\.\d{1,6}\.\d{1,6}$")]
    private static partial Regex Release();

    public static bool IsValid(AgentReport report) =>
        report.AgentVersion is { } version && Release().IsMatch(version)
        && report.FromVersion is { } from && Release().IsMatch(from)
        && Systems.Contains(report.Os) && Architectures.Contains(report.Arch) && Channels.Contains(report.Channel) && Results.Contains(report.Result);

    public async Task SaveAsync(AgentReport report, long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO sites.agent_reports (agent_version, from_version, os, arch, channel, result, created_at)
            VALUES ({report.AgentVersion}, {report.FromVersion}, {report.Os}, {report.Arch}, {report.Channel}, {report.Result}, {time.GetUtcNow()})
            """, cancellationToken);

        // AGT-27: the owner hears of a blocked update; the agent keeps its old version.
        if (report.Result == "blocked")
            await inbox.AddAsync(ownerUserId, $"به‌روزرسانی برنامه‌ی رابط دالان به نسخه‌ی {report.AgentVersion} انجام نشد",
                "فایل نسخه‌ی جدید پس از دانلود حذف شد. ممکن است آنتی‌ویروس آن را حذف کرده باشد. برنامه‌ی رابط دالان همچنان با نسخه‌ی قبلی کار می‌کند. " +
                "The new agent file was removed after the download, maybe by an antivirus; the agent keeps its old version.",
                null, cancellationToken);

        await HaltIfBadAsync(db, report.AgentVersion!, cancellationToken);
    }

    /// <summary>ADM-31: the first report that puts the version over the limit halts it, once.</summary>
    private async Task HaltIfBadAsync(SitesDb db, string version, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        var counts = (await db.Database.SqlQuery<AgentReportCounts>($"""
            SELECT count(*)::int AS tries, count(*) FILTER (WHERE result <> 'success')::int AS failures
            FROM sites.agent_reports WHERE agent_version = {version}
            """).ToListAsync(cancellationToken))[0];
        var (tries, failures) = (counts.Tries, counts.Failures);
        if (tries < settings.AgentHaltMinReports || failures * 100 <= settings.AgentHaltFailurePercent * tries) return;

        var halted = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO sites.agent_halts (version, halted_at) VALUES ({version}, {time.GetUtcNow()}) ON CONFLICT DO NOTHING
            """, cancellationToken);
        if (halted == 0) return;
        var percent = Percent(failures, tries);
        foreach (var admin in await users.AdminIdsAsync(cancellationToken))
            await inbox.AddAsync(admin, $"انتشار نسخه‌ی {version} برنامه‌ی رابط دالان متوقف شد",
                string.Create(CultureInfo.InvariantCulture,
                    $"{percent}٪ از {tries} به‌روزرسانی ناموفق بود. در بخش «نمای کلی» پنل مدیریت می‌توانید انتشار را از سر بگیرید. " +
                    $"{percent}% of {tries} updates failed; start it again in the admin overview."),
                "/dashboard/admin", cancellationToken);
    }

    public static int Percent(int failures, int tries) => tries == 0 ? 0 : (int)Math.Round(failures * 100.0 / tries);

    /// <summary>SITE-43: a halted version is not offered.</summary>
    public async Task<bool> IsHaltedAsync(string version, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<bool>(
            $"SELECT EXISTS (SELECT 1 FROM sites.agent_halts WHERE version = {version}) AS \"Value\"").FirstAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AgentUpdateStats>> StatsAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Database.SqlQuery<AgentStatsRow>($"""
            SELECT r.agent_version AS version, r.channel, count(*)::int AS tries,
                   count(*) FILTER (WHERE r.result = 'success')::int AS successes,
                   EXISTS (SELECT 1 FROM sites.agent_halts h WHERE h.version = r.agent_version) AS halted,
                   EXISTS (SELECT 1 FROM sites.agent_public p WHERE p.version = r.agent_version) AS public
            FROM sites.agent_reports r GROUP BY r.agent_version, r.channel
            """).ToListAsync(cancellationToken);
        return [.. rows
            .OrderByDescending(r => Version.Parse(r.Version)).ThenBy(r => r.Channel, StringComparer.Ordinal)
            .Select(r => new AgentUpdateStats(r.Version, r.Channel, r.Tries, r.Successes, r.Halted, r.Public))];
    }

    /// <summary>ADM-31: an admin starts a halted version again. False when it was not halted.</summary>
    public async Task<bool> ResumeAsync(string version, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.ExecuteSqlAsync($"DELETE FROM sites.agent_halts WHERE version = {version}", cancellationToken) > 0;
    }

    /// <summary>ADM-32: the user turned on beta versions of the agent.</summary>
    public async Task<bool> IsBetaAsync(long userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<bool>(
            $"SELECT EXISTS (SELECT 1 FROM sites.agent_beta WHERE user_id = {userId}) AS \"Value\"").FirstAsync(cancellationToken);
    }

    public async Task SetBetaAsync(long userId, bool beta, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (beta)
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO sites.agent_beta (user_id, created_at) VALUES ({userId}, {time.GetUtcNow()}) ON CONFLICT DO NOTHING", cancellationToken);
        else
            await db.Database.ExecuteSqlAsync($"DELETE FROM sites.agent_beta WHERE user_id = {userId}", cancellationToken);
    }

    /// <summary>ADM-32: an admin made this version public: every agent is offered it.</summary>
    public async Task<bool> IsPublicAsync(string version, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<bool>(
            $"SELECT EXISTS (SELECT 1 FROM sites.agent_public WHERE version = {version}) AS \"Value\"").FirstAsync(cancellationToken);
    }

    /// <summary>False when <paramref name="version"/> is not like 1.130.0.</summary>
    public async Task<bool> MakePublicAsync(string version, CancellationToken cancellationToken)
    {
        if (!Release().IsMatch(version)) return false;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO sites.agent_public (version, made_public_at) VALUES ({version}, {time.GetUtcNow()}) ON CONFLICT DO NOTHING", cancellationToken);
        return true;
    }
}
