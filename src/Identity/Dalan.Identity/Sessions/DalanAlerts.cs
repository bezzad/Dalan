using System.Buffers.Text;
using System.Security.Cryptography;
using Dalan.Identity.Data;
using Dalan.Notification.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.Sessions;

/// <summary>NTF-15 to NTF-17: Dalan's own security alerts, the revoke link that ends every session, and the known devices.</summary>
internal sealed class DalanAlerts(
    IDbContextFactory<IdentityDb> dbFactory,
    ISecurityAlerts alerts,
    IOptionsMonitor<IdentityOptions> options,
    TimeProvider time,
    SecurityLog log)
{
    /// <summary>NTF-17: a random id of this browser, kept for years; only its hash is stored.</summary>
    public const string DeviceCookieName = "__Host-dalan_device";

    public enum Kind
    {
        Password,
        SecondFactorOn,
        SecondFactorOff,
        NewDevice,
    }

    /// <summary>NTF-15, NTF-16: makes a one-time revoke link and sends the alert with it.</summary>
    public async Task SendAsync(long userId, Kind kind, string device, CancellationToken cancellationToken)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow();
        var expires = now.AddHours(options.CurrentValue.RevokeLinkHours);
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            await db.Database.ExecuteSqlAsync($"""
                DELETE FROM identity.revoke_links WHERE user_id = {userId} AND expires_at <= {now};
                INSERT INTO identity.revoke_links (token_hash, user_id, expires_at) VALUES ({Hash(token)}, {userId}, {expires});
                """, cancellationToken);
        }

        const string Revoke = "اگر این فعالیت را نمی‌شناسید، با این لینک همه‌ی نشست‌های حسابتان را ببندید.";
        var (title, text) = kind switch
        {
            Kind.Password => ("رمز عبور دالان عوض شد", Revoke),
            Kind.SecondFactorOn => ("تأیید دومرحله‌ای دالان روشن شد", Revoke),
            Kind.SecondFactorOff => ("تأیید دومرحله‌ای دالان خاموش شد", Revoke),
            _ => ("ورود به دالان از دستگاهی جدید", $"{device}. {Revoke}"),
        };
        alerts.Send(userId, new SecurityAlert(title, text, "/revoke#" + token));
    }

    /// <summary>NTF-16: ends every session of the token's user and forgets their trusted browsers. Null: a bad link.</summary>
    public async Task<int?> RevokeAsync(string? token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 100) return null;
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // One statement takes the link, so of two calls only one wins.
        var users = await db.Database.SqlQuery<long>($"""
            UPDATE identity.revoke_links SET used_at = {now}
            WHERE token_hash = {Hash(token)} AND used_at IS NULL AND expires_at > {now}
            RETURNING user_id AS "Value"
            """).ToListAsync(cancellationToken);
        if (users.Count == 0) return null;
        var userId = users[0];
        var ended = await db.Sessions.Where(s => s.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM identity.trusted_devices WHERE user_id = {userId}", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        log.SessionsEnded(userId, ended);
        return ended;
    }

    /// <summary>
    /// NTF-17: true when this browser is new for a user who has known devices. Either way the browser is known after it,
    /// and only the newest Identity:KnownDevicesPerUser stay.
    /// </summary>
    public async Task<bool> LearnDeviceAsync(HttpContext http, long userId)
    {
        var token = http.Request.Cookies[DeviceCookieName];
        if (string.IsNullOrEmpty(token) || token.Length > 100)
        {
            token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
            http.Response.Cookies.Append(DeviceCookieName, token, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                MaxAge = TimeSpan.FromDays(400),
            });
        }

        var hash = Hash(token);
        var now = time.GetUtcNow();
        var keep = Math.Max(1, options.CurrentValue.KnownDevicesPerUser);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var known = await db.Database.SqlQuery<int>($"""
            SELECT (CASE WHEN EXISTS (SELECT 1 FROM identity.known_devices WHERE user_id = {userId} AND device_hash = {hash}) THEN 2
                         WHEN EXISTS (SELECT 1 FROM identity.known_devices WHERE user_id = {userId}) THEN 1 ELSE 0 END) AS "Value"
            """).SingleAsync(http.RequestAborted);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.known_devices (user_id, device_hash, seen_at) VALUES ({userId}, {hash}, {now})
            ON CONFLICT (user_id, device_hash) DO UPDATE SET seen_at = EXCLUDED.seen_at;
            DELETE FROM identity.known_devices WHERE user_id = {userId} AND device_hash NOT IN
                (SELECT device_hash FROM identity.known_devices WHERE user_id = {userId} ORDER BY seen_at DESC LIMIT {keep});
            """, http.RequestAborted);
        return known == 1;
    }

    private static byte[] Hash(string token) => SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));
}
