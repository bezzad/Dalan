using System.Globalization;
using System.Security.Cryptography;
using Dalan.Admin.Contracts;
using Dalan.Notification.Contracts;
using Dalan.Sites.Data;
using Dalan.Sites.Names;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Passkeys;

/// <summary>SITE-62: what a lock call gets: locked now, or a code for a device with the passkey to approve.</summary>
internal sealed record LockAnswer(bool Locked, string? Code = null, string? ApproveUrl = null, DateTimeOffset? ExpiresAt = null)
{
    /// <summary>AGT-35: the device page as a QR in text, for the terminal.</summary>
    public string? Qr => ApproveUrl is null ? null : PasskeyLinks.TerminalQr(ApproveUrl);
}

/// <summary>A computer that waits for a passkey's approval.</summary>
internal sealed record LockAskRow(long Id, long SiteId, string Code, byte[] ProofHash, byte[] TunnelHash, DateTimeOffset ExpiresAt);

/// <summary>
/// SITE-60, SITE-62: a console site locked to one computer. Dalan keeps only the SHA-256 of the computer's proof (a secret only
/// root reads there, AGT-35) and of its tunnel token (the agent sends it with its session). The proof makes passkey links once
/// the owner has a passkey; the token keeps the site on that computer.
/// </summary>
internal sealed partial class ConsoleLocks(
    IDbContextFactory<SitesDb> dbFactory, PasskeyStore passkeys, IAuditLog audit, IInbox inbox, IOptionsMonitor<SitesOptions> options,
    TimeProvider time, ILogger<ConsoleLocks> logger)
{
    /// <summary>A proof or token as the agent sends it: long and random (AGT-35 sends 43 characters).</summary>
    public static bool Good(string? value) => value is { Length: >= 20 and <= 200 };

    /// <summary>SITE-60: the owner needs a passkey session or the proof for a new link: a passkey or a lock exists.</summary>
    public async Task<bool> NeedsProofAsync(long ownerUserId, CancellationToken cancellationToken) =>
        (await passkeys.ListAsync(ownerUserId, cancellationToken)).Count > 0 || await HasAnyAsync(ownerUserId, cancellationToken);

    /// <summary>SITE-60: the proof is the proof of one of the owner's locks.</summary>
    public async Task<bool> ProofMatchesAsync(long ownerUserId, string? proof, CancellationToken cancellationToken)
    {
        if (!Good(proof)) return false;
        var hash = PasskeyStore.Hash(proof!);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM sites.console_locks l JOIN sites.sites s ON s.id = l.site_id
            WHERE s.owner_user_id = {ownerUserId} AND l.proof_hash = {hash}
            """).AnyAsync(cancellationToken);
    }

    public async Task<bool> HasAnyAsync(long ownerUserId, CancellationToken cancellationToken) =>
        (await LockedSiteIdsAsync(ownerUserId, cancellationToken)).Count > 0;

    /// <summary>SITE-62: the ids of the owner's locked sites, for "locked" in the list of sites.</summary>
    public async Task<HashSet<long>> LockedSiteIdsAsync(long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = await db.Database.SqlQuery<long>($"""
            SELECT l.site_id AS "Value" FROM sites.console_locks l JOIN sites.sites s ON s.id = l.site_id WHERE s.owner_user_id = {ownerUserId}
            """).ToListAsync(cancellationToken);
        return [.. ids];
    }

    /// <summary>
    /// SITE-62: locks the site with this proof and tunnel token: at once when the site's lock has this proof, or for the owner's
    /// first lock with no passkey; else a code (the same for the same proof while it lives) that a passkey approves.
    /// </summary>
    public async Task<LockAnswer> LockAsync(long ownerUserId, Site site, string proof, string tunnel, string address, CancellationToken cancellationToken)
    {
        var proofHash = PasskeyStore.Hash(proof);
        var tunnelHash = PasskeyStore.Hash(tunnel);
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var same = await db.Database.ExecuteSqlAsync($"""
            UPDATE sites.console_locks SET tunnel_hash = {tunnelHash} WHERE site_id = {site.Id} AND proof_hash = {proofHash}
            """, cancellationToken);
        if (same == 1) return new LockAnswer(true);

        if (!await NeedsProofAsync(ownerUserId, cancellationToken))
        {
            await SetAsync(db, site.Id, proofHash, tunnelHash, now, cancellationToken);
            await LockedAsync(ownerUserId, site.Name, address, "first lock", cancellationToken);
            return new LockAnswer(true);
        }

        var settings = options.CurrentValue;
        await db.Database.ExecuteSqlAsync($"DELETE FROM sites.console_lock_asks WHERE expires_at <= {now}", cancellationToken);
        var waiting = await db.Database.SqlQuery<LockAskRow>($"""
            SELECT id, site_id, code, proof_hash, tunnel_hash, expires_at FROM sites.console_lock_asks
            WHERE owner_user_id = {ownerUserId} AND site_id = {site.Id} AND proof_hash = {proofHash}
            """).FirstOrDefaultAsync(cancellationToken);
        var approve = $"{settings.UrlOf(site.Name)}{PasskeyGate.PagePath}/device";
        if (waiting is not null)
        {
            // The agent asks again with the same proof while it waits: the same code, and the newest tunnel token.
            await db.Database.ExecuteSqlAsync(
                $"UPDATE sites.console_lock_asks SET tunnel_hash = {tunnelHash} WHERE id = {waiting.Id}", cancellationToken);
            return new LockAnswer(false, waiting.Code, approve, waiting.ExpiresAt);
        }

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var expires = now.AddMinutes(settings.PasskeyQrMinutes);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO sites.console_lock_asks (owner_user_id, site_id, code, proof_hash, tunnel_hash, created_at, expires_at)
            VALUES ({ownerUserId}, {site.Id}, {code}, {proofHash}, {tunnelHash}, {now}, {expires})
            """, cancellationToken);
        await audit.RecordAsync(ownerUserId, "site.console.lock_ask", $"site {site.Name}", $"address {address}", cancellationToken);
        return new LockAnswer(false, code, approve, expires);
    }

    /// <summary>SITE-62: a passkey session approves a waiting computer by its code. Returns the site's name, else null.</summary>
    public async Task<string?> ApproveAsync(long ownerUserId, string? code, string address, CancellationToken cancellationToken)
    {
        if (code?.Trim() is not { Length: 6 } clean) return null;
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ask = await db.Database.SqlQuery<LockAskRow>($"""
            SELECT id, site_id, code, proof_hash, tunnel_hash, expires_at FROM sites.console_lock_asks
            WHERE owner_user_id = {ownerUserId} AND code = {clean} AND expires_at > {now}
            """).FirstOrDefaultAsync(cancellationToken);
        if (ask is null) return null;
        var name = await db.Sites.Where(s => s.Id == ask.SiteId && s.OwnerUserId == ownerUserId).Select(s => s.Name).FirstOrDefaultAsync(cancellationToken);
        if (name is null) return null;
        await db.Database.ExecuteSqlAsync($"DELETE FROM sites.console_lock_asks WHERE id = {ask.Id}", cancellationToken);
        await SetAsync(db, ask.SiteId, ask.ProofHash, ask.TunnelHash, now, cancellationToken);
        await LockedAsync(ownerUserId, name, address, "approved with a passkey", cancellationToken);
        return name;
    }

    /// <summary>SITE-62: of these sites, the first locked one whose token is not the lock's; null when all may go online.</summary>
    public async Task<string?> RefusedAsync(long ownerUserId, IReadOnlyCollection<string> names, IReadOnlyDictionary<string, string>? tokens,
        CancellationToken cancellationToken)
    {
        if (names.Count == 0) return null;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var locks = await db.Database.SqlQuery<SiteLockRow>($"""
            SELECT s.name, l.tunnel_hash FROM sites.console_locks l JOIN sites.sites s ON s.id = l.site_id WHERE s.owner_user_id = {ownerUserId}
            """).ToListAsync(cancellationToken);
        foreach (var locked in locks.Where(l => names.Contains(l.Name)))
        {
            var token = tokens?.GetValueOrDefault(locked.Name);
            if (!Good(token) || !CryptographicOperations.FixedTimeEquals(PasskeyStore.Hash(token!), locked.TunnelHash)) return locked.Name;
        }

        return null;
    }

    private static Task<int> SetAsync(SitesDb db, long siteId, byte[] proofHash, byte[] tunnelHash, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO sites.console_locks (site_id, proof_hash, tunnel_hash, created_at) VALUES ({siteId}, {proofHash}, {tunnelHash}, {now})
            ON CONFLICT (site_id) DO UPDATE SET proof_hash = EXCLUDED.proof_hash, tunnel_hash = EXCLUDED.tunnel_hash, created_at = EXCLUDED.created_at
            """, cancellationToken);

    /// <summary>SITE-62: the audit log and a notice in the owner's inbox; a notice that fails does not undo the lock.</summary>
    private async Task LockedAsync(long ownerUserId, string site, string address, string how, CancellationToken cancellationToken)
    {
        await audit.RecordAsync(ownerUserId, "site.console.lock", $"site {site}", $"address {address}; {how}", cancellationToken);
        var host = $"{site}.{options.CurrentValue.Domain}";
        try
        {
            await inbox.AddAsync(ownerUserId, $"کنسول {host} به یک کامپیوتر قفل شد",
                $"نشانی: {address}. از این پس فقط روی همین کامپیوتر می‌توانید کنسول را اجرا کنید. اگر این تغییر را شما انجام نداده‌اید، به پشتیبانی اطلاع دهید. The console {host} is now locked to the computer at {address}. Contact support if you didn't make this change.",
                "/dashboard/consoles", cancellationToken);
        }
#pragma warning disable CA1031 // The lock is saved; a notice that failed must not fail the call.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        {
            Log.NoticeFailed(logger, site, exception.GetType().Name);
        }
    }

    private sealed record SiteLockRow(string Name, byte[] TunnelHash);

    private static partial class Log
    {
        [LoggerMessage(EventId = 7307, Level = LogLevel.Warning, Message = "The console lock notice of {Site} failed: {Error}")]
        public static partial void NoticeFailed(ILogger logger, string site, string error);
    }
}
