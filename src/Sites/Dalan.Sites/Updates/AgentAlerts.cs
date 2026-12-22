using System.Text.RegularExpressions;
using Dalan.Notification.Contracts;
using Dalan.Sites.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Updates;

/// <summary>NTF-18: what the agent posts. The text and the link are the server's own.</summary>
internal sealed record AgentAlert(string? Kind, string? Site, string? Token);

/// <summary>NTF-18: the console's alerts (a passkey change, a new PC) to the owner, with the console's revoke link.</summary>
internal sealed partial class AgentAlerts(
    IDbContextFactory<SitesDb> dbFactory, ISecurityAlerts alerts, IOptionsMonitor<SitesOptions> options, TimeProvider time)
{
    public enum Result
    {
        Sent,
        Bad,
        TooMany,
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{43,100}$")]
    private static partial Regex Token();

    public async Task<Result> SendAsync(AgentAlert alert, long userId, CancellationToken cancellationToken)
    {
        var (title, text) = alert.Kind switch
        {
            "console_passkey" => ("کلیدهای عبور کنسول عوض شد", "یک کلید عبور برای کنسول دالان در سایت {0} اضافه یا حذف شد."),
            "new_pc" => ("کنسول دالان روی کامپیوتری جدید", "کنسول دالان برای سایت {0} روی کامپیوتری جدید راه افتاد."),
            _ => ("", ""),
        };
        var site = alert.Site?.Trim().ToLowerInvariant() ?? "";
        if (title.Length == 0 || alert.Token is not { } token || !Token().IsMatch(token) || site.Length is 0 or > 63) return Result.Bad;

        var now = time.GetUtcNow();
        var dayAgo = now.AddDays(-1);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.Sites.AnyAsync(s => s.Name == site && s.OwnerUserId == userId, cancellationToken)) return Result.Bad;
        var today = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM sites.agent_alerts WHERE user_id = {userId} AND created_at > {dayAgo}
            """).SingleAsync(cancellationToken);
        if (today >= options.CurrentValue.AgentAlertsPerDay) return Result.TooMany;
        await db.Database.ExecuteSqlAsync($"""
            DELETE FROM sites.agent_alerts WHERE created_at <= {dayAgo};
            INSERT INTO sites.agent_alerts (user_id, kind, created_at) VALUES ({userId}, {alert.Kind}, {now});
            """, cancellationToken);

        var revoke = "اگر این فعالیت را نمی‌شناسید، با این لینک همه‌ی نشست‌های کنسول را ببندید.";
        alerts.Send(userId, new SecurityAlert(title, string.Format(System.Globalization.CultureInfo.InvariantCulture, text, site) + " " + revoke,
            options.CurrentValue.UrlOf(site) + "/.console/revoke#" + token));
        return Result.Sent;
    }
}
