using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Dalan.Sites.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Passkeys;

/// <summary>A saved passkey. <see cref="PublicKey"/> is the COSE key the authenticator gave.</summary>
internal sealed record PasskeyRow(
    long Id, long OwnerUserId, byte[] CredentialId, byte[] PublicKey, byte[] UserHandle, long SignCount, string Name,
    DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);

/// <summary>A live one-time link: whose it is and the site it was made on.</summary>
internal sealed record PasskeyLinkRow(long OwnerUserId, string SiteName);

/// <summary>
/// SITE-30 to SITE-33: the owners' passkeys, their user handles and the one-time links. The ids of the passkeys that exist are
/// also in memory, so a session of a removed passkey ends at once with no database call per request.
/// </summary>
internal sealed class PasskeyStore(IDbContextFactory<SitesDb> dbFactory, IOptionsMonitor<SitesOptions> options, TimeProvider time)
{
    /// <summary>Passkey id to owner.</summary>
    private readonly ConcurrentDictionary<long, long> _live = new();

    /// <summary>256 random bits: long and random, so SHA-256 is enough to store it.</summary>
    public static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    public bool IsLive(long passkeyId, long ownerUserId) => _live.TryGetValue(passkeyId, out var owner) && owner == ownerUserId;

    /// <summary>SITE-64: the owner has at least one passkey.</summary>
    public bool HasAny(long ownerUserId) => _live.Any(pair => pair.Value == ownerUserId);

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Database.SqlQuery<PasskeyRow>($"""
            SELECT id, owner_user_id, credential_id, public_key, user_handle, sign_count, name, created_at, last_used_at FROM sites.passkeys
            """).ToListAsync(cancellationToken);
        _live.Clear();
        foreach (var row in rows) _live[row.Id] = row.OwnerUserId;
    }

    public async Task<List<PasskeyRow>> ListAsync(long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<PasskeyRow>($"""
            SELECT id, owner_user_id, credential_id, public_key, user_handle, sign_count, name, created_at, last_used_at
            FROM sites.passkeys WHERE owner_user_id = {ownerUserId} ORDER BY id
            """).ToListAsync(cancellationToken);
    }

    /// <summary>SITE-30: the owner's random user handle; made on first use and kept, also after a revoke.</summary>
    public async Task<byte[]> UserHandleAsync(long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO sites.passkey_users (owner_user_id, user_handle, created_at)
            VALUES ({ownerUserId}, {RandomNumberGenerator.GetBytes(32)}, {time.GetUtcNow()}) ON CONFLICT DO NOTHING
            """, cancellationToken);
        return await db.Database.SqlQuery<byte[]>(
            $"SELECT user_handle AS \"Value\" FROM sites.passkey_users WHERE owner_user_id = {ownerUserId}").FirstAsync(cancellationToken);
    }

    /// <summary>SITE-31: a new one-time link on this site of the owner's, live <paramref name="minutes"/> (else
    /// <c>Sites:PasskeyLinkMinutes</c>). Returns the token, shown only now.</summary>
    public async Task<string> NewLinkAsync(long ownerUserId, string siteName, CancellationToken cancellationToken, int? minutes = null)
    {
        var token = NewToken();
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // Old rows go; a used or late link is useless.
        await db.Database.ExecuteSqlAsync($"DELETE FROM sites.passkey_links WHERE expires_at <= {now}", cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO sites.passkey_links (token_hash, owner_user_id, site_name, created_at, expires_at)
            VALUES ({Hash(token)}, {ownerUserId}, {siteName}, {now}, {now.AddMinutes(minutes ?? options.CurrentValue.PasskeyLinkMinutes)})
            """, cancellationToken);
        return token;
    }

    /// <summary>SITE-31: the link, when it is unused, in time, and its site is still its owner's; else null.</summary>
    public async Task<PasskeyLinkRow?> FindLinkAsync(string token, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<PasskeyLinkRow>($"""
            SELECT l.owner_user_id, l.site_name FROM sites.passkey_links l
            JOIN sites.sites s ON s.name = l.site_name AND s.owner_user_id = l.owner_user_id
            WHERE l.token_hash = {Hash(token)} AND l.used_at IS NULL AND l.expires_at > {time.GetUtcNow()}
            """).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// SITE-31: spends the link and saves the passkey, in one transaction. Null when the link was spent meanwhile, is late, or
    /// the credential is already saved; else the new passkey's id.
    /// </summary>
    public async Task<long?> AddAsync(
        string token, long ownerUserId, byte[] credentialId, byte[] publicKey, byte[] userHandle, uint signCount, string name,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var spent = await db.Database.ExecuteSqlAsync($"""
            UPDATE sites.passkey_links SET used_at = {now}
            WHERE token_hash = {Hash(token)} AND owner_user_id = {ownerUserId} AND used_at IS NULL AND expires_at > {now}
            """, cancellationToken);
        if (spent != 1) return null;
        var id = await db.Database.SqlQuery<long>($"""
            INSERT INTO sites.passkeys (owner_user_id, credential_id, public_key, user_handle, sign_count, name, created_at)
            VALUES ({ownerUserId}, {credentialId}, {publicKey}, {userHandle}, {(long)signCount}, {name}, {now})
            ON CONFLICT (credential_id) DO NOTHING
            RETURNING id AS "Value"
            """).ToListAsync(cancellationToken);
        if (id.Count != 1) return null;
        await transaction.CommitAsync(cancellationToken);
        _live[id[0]] = ownerUserId;
        return id[0];
    }

    /// <summary>SITE-30: after a login: the new sign count and the time of use.</summary>
    public async Task UsedAsync(long passkeyId, uint signCount, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            UPDATE sites.passkeys SET sign_count = {(long)signCount}, last_used_at = {time.GetUtcNow()} WHERE id = {passkeyId}
            """, cancellationToken);
    }

    /// <summary>SITE-33: removes one passkey of the owner's, or all of them (and every unused link). Returns how many went.</summary>
    public async Task<int> DeleteAsync(long ownerUserId, long? passkeyId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var gone = passkeyId is { } one
            ? await db.Database.SqlQuery<long>($"""
                DELETE FROM sites.passkeys WHERE owner_user_id = {ownerUserId} AND id = {one} RETURNING id AS "Value"
                """).ToListAsync(cancellationToken)
            : await db.Database.SqlQuery<long>($"""
                DELETE FROM sites.passkeys WHERE owner_user_id = {ownerUserId} RETURNING id AS "Value"
                """).ToListAsync(cancellationToken);
        if (passkeyId is null)
            await db.Database.ExecuteSqlAsync($"DELETE FROM sites.passkey_links WHERE owner_user_id = {ownerUserId}", cancellationToken);
        foreach (var id in gone) _live.TryRemove(id, out _);
        return gone.Count;
    }

    /// <summary>AUTH-46: the passkeys and links of a merged account move to the kept one; a second user handle is dropped.</summary>
    public static async Task UserMergedAsync(SitesDb db, long fromUserId, long intoUserId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync(
            $"UPDATE sites.passkeys SET owner_user_id = {intoUserId} WHERE owner_user_id = {fromUserId}", cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"UPDATE sites.passkey_links SET owner_user_id = {intoUserId} WHERE owner_user_id = {fromUserId}", cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            UPDATE sites.passkey_users SET owner_user_id = {intoUserId} WHERE owner_user_id = {fromUserId}
            AND NOT EXISTS (SELECT 1 FROM sites.passkey_users WHERE owner_user_id = {intoUserId})
            """, cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM sites.passkey_users WHERE owner_user_id = {fromUserId}", cancellationToken);
    }
}
