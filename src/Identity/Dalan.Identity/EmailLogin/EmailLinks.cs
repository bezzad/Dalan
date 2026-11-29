using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Dalan.Admin.Contracts;
using Dalan.Identity.Data;
using Dalan.Notification.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.EmailLogin;

/// <summary>What a proof link found: the user and the address it proves, or null when the link is used, old or unknown.</summary>
internal sealed record ProvenEmail(long UserId, string Email);

/// <summary>AUTH-49: the link that proves an email. 256 random bits; only the SHA-256 is kept.</summary>
internal sealed class EmailLinks(
    IDbContextFactory<IdentityDb> dbFactory,
    IEmailSender email,
    IAccessLog accessLog,
    IConfiguration configuration,
    IOptionsMonitor<IdentityOptions> options,
    TimeProvider time)
{
    public enum Sent { Ok, TooSoon, TooMany, Failed }

    /// <summary>
    /// Keeps the address as the user's unproven email and sends one link, within the email limits: one link per
    /// Identity:EmailWaitSeconds for a user, Identity:EmailPerAddressPerDay for an address. A sent link is recorded with the
    /// address and the caller (ADM-04), like an email code.
    /// </summary>
    public async Task<Sent> SendAsync(long userId, string address, ConnectionInfo caller, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var waitFrom = now.AddSeconds(-settings.EmailWaitSeconds);
        if (await db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM identity.email_links WHERE user_id = {userId} AND sent_at > {waitFrom}
                """).SingleAsync(cancellationToken) > 0)
            return Sent.TooSoon;

        var dayAgo = now.AddDays(-1);
        var today = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM identity.email_links WHERE email = {address} AND sent_at > {dayAgo}
            """).SingleAsync(cancellationToken);
        if (today >= settings.EmailPerAddressPerDay) return Sent.TooMany;

        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var expires = now.AddHours(settings.EmailLinkHours);
        await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.users SET unverified_email = {address} WHERE id = {userId};
            INSERT INTO identity.email_links (token_hash, user_id, email, sent_at, expires_at)
            VALUES ({Hash(token)}, {userId}, {address}, {now}, {expires});
            """, cancellationToken);
        var site = (configuration["Admin:SiteUrl"] ?? "").TrimEnd('/');
        if (!await email.SendVerifyLinkAsync(address, $"{site}/verify-email?token={token}", cancellationToken)) return Sent.Failed;
        await accessLog.RecordEmailAsync(address, caller.RemoteIpAddress, caller.RemotePort, cancellationToken);
        return Sent.Ok;
    }

    /// <summary>The user and address of a live link, or null.</summary>
    public async Task<ProvenEmail?> FindAsync(string? token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 100) return null;
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Database.SqlQuery<string>($"""
            SELECT user_id::text || ' ' || email AS "Value" FROM identity.email_links
            WHERE token_hash = {Hash(token)} AND used_at IS NULL AND expires_at > {now}
            """).ToListAsync(cancellationToken);
        if (rows.Count == 0) return null;
        var parts = rows[0].Split(' ', 2);
        return new ProvenEmail(long.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), parts[1]);
    }

    /// <summary>Spends a live link: it works once. False when another call spent it first.</summary>
    public async Task<bool> UseAsync(string token, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.email_links SET used_at = {now}
            WHERE token_hash = {Hash(token)} AND used_at IS NULL AND expires_at > {now}
            """, cancellationToken) == 1;
    }

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
