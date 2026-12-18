using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dalan.Identity.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Dalan.Identity.OAuth;

/// <summary>AUTH-65: one row of <c>identity.oauth_keys</c>. <see cref="PrivateKey"/> is null for the root key (it lives in the
/// configuration or the key file); a rotated key is kept sealed with a key derived from the root.</summary>
internal sealed record KeyRow(string Kid, byte[]? PrivateKey, DateTimeOffset CreatedAt, DateTimeOffset ActiveFrom);

/// <summary>
/// AUTH-65: the keys that sign ID tokens. The root key (<see cref="OAuthKey"/>) signs first and keeps the <c>sub</c> key and
/// Dalan's own session tokens, so rotation changes neither. Every <c>Identity:OAuthKeyRotateDays</c> a new key is made and
/// published at once; it signs only after <c>Identity:OAuthKeyPublishHours</c>, so every client has seen it in the JWKS. A key
/// that stopped signing stays in the JWKS <c>Identity:OAuthKeyKeepDays</c>, so its tokens still check. The JWKS never has a
/// private part.
/// </summary>
internal sealed class SigningKeys(
    OAuthKey root, IDbContextFactory<IdentityDb> dbFactory, IOptionsMonitor<IdentityOptions> options, TimeProvider time) : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<string, ECDsaSecurityKey> _keys = [];
    private List<KeyRow>? _rows;
    private DateTimeOffset _readAt;

    /// <summary>The key that signs now.</summary>
    public async Task<SecurityKey> CurrentAsync(CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(cancellationToken);
        var now = time.GetUtcNow();
        var current = rows.Where(r => r.ActiveFrom <= now).MaxBy(r => r.ActiveFrom)!;
        return Key(current);
    }

    /// <summary>The public keys: the one that signs, the next one, and those that stopped less than KeepDays ago.</summary>
    public async Task<JwksJson> JwksAsync(CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(cancellationToken);
        return new JwksJson([.. Published(rows).Select(row => OAuthKey.Jwk((ECDsaSecurityKey)Key(row)))]);
    }

    /// <summary>AUTH-64: the published keys, to check an ID token Dalan gave (a logout hint).</summary>
    public async Task<IReadOnlyList<SecurityKey>> ValidationKeysAsync(CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(cancellationToken);
        return [.. Published(rows).Select(Key)];
    }

    private IEnumerable<KeyRow> Published(List<KeyRow> rows)
    {
        var now = time.GetUtcNow();
        var keep = TimeSpan.FromDays(options.CurrentValue.OAuthKeyKeepDays);
        var ordered = rows.OrderBy(r => r.ActiveFrom).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            // A key stops signing when the next key that already signs starts.
            var next = ordered.Skip(i + 1).FirstOrDefault(r => r.ActiveFrom <= now);
            if (next is null || next.ActiveFrom + keep > now) yield return ordered[i];
        }
    }

    /// <summary>The rows, read again each minute; the root row is made at the first start; a due rotation is made here.</summary>
    private async Task<List<KeyRow>> RowsAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (_rows is { } cached && now - _readAt < TimeSpan.FromMinutes(1) && !Due(cached, now)) return cached;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var rows = await ReadAsync(db, cancellationToken);
            if (!rows.Any(r => r.Kid == root.Kid))
            {
                // The first start with this rule (or a root key the admin replaced): it signs at once, as before. A replaced root
                // is gone from this server, so its row goes too.
                await db.Database.ExecuteSqlAsync($"""
                    DELETE FROM identity.oauth_keys WHERE private_key IS NULL;
                    INSERT INTO identity.oauth_keys (kid, private_key, created_at, active_from) VALUES ({root.Kid}, NULL, {now}, {now})
                    ON CONFLICT (kid) DO NOTHING;
                    """, cancellationToken);
                rows = await ReadAsync(db, cancellationToken);
            }

            if (Due(rows, now))
            {
                using var made = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var kid = OAuthKey.Thumbprint(made.ExportParameters(includePrivateParameters: false));
                var sealedKey = Seal(made.ExportPkcs8PrivateKey());
                var activeFrom = now.AddHours(options.CurrentValue.OAuthKeyPublishHours);
                await db.Database.ExecuteSqlAsync($"""
                    INSERT INTO identity.oauth_keys (kid, private_key, created_at, active_from) VALUES ({kid}, {sealedKey}, {now}, {activeFrom})
                    """, cancellationToken);
                rows = await ReadAsync(db, cancellationToken);
            }

            // A rotated key out of the JWKS is never used again: its private part goes. The root row stays (its key is not here).
            var gone = rows.Except(Published(rows)).Where(r => r.PrivateKey is not null).Select(r => r.Kid).ToArray();
            if (gone.Length > 0)
            {
                await db.Database.ExecuteSqlAsync($"DELETE FROM identity.oauth_keys WHERE kid = ANY({gone})", cancellationToken);
                rows = [.. rows.Where(r => !gone.Contains(r.Kid))];
            }

            _rows = rows;
            _readAt = now;
            return rows;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>A new key is due when the newest one was made RotateDays ago (0 turns rotation off).</summary>
    private bool Due(List<KeyRow> rows, DateTimeOffset now)
    {
        var days = options.CurrentValue.OAuthKeyRotateDays;
        return days > 0 && rows.Count > 0 && rows.Max(r => r.CreatedAt).AddDays(days) <= now;
    }

    private static async Task<List<KeyRow>> ReadAsync(IdentityDb db, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<KeyRow>($"SELECT kid, private_key, created_at, active_from FROM identity.oauth_keys")
            .ToListAsync(cancellationToken);

    private SecurityKey Key(KeyRow row)
    {
        if (row.PrivateKey is null) return root.Kid == row.Kid ? root.Key : throw new InvalidOperationException("Unknown root key.");
        lock (_keys)
        {
            if (_keys.TryGetValue(row.Kid, out var known)) return known;
            var ecdsa = ECDsa.Create();
            ecdsa.ImportPkcs8PrivateKey(Open(row.PrivateKey), out _);
            var key = new ECDsaSecurityKey(ecdsa) { KeyId = row.Kid };
            _keys[row.Kid] = key;
            return key;
        }
    }

    /// <summary>AES-GCM with a key derived from the root key, so a copy of the database alone signs nothing.</summary>
    private byte[] Seal(byte[] plain)
    {
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var cipher = new byte[plain.Length];
        var tag = new byte[AesGcm.TagByteSizes.MaxSize];
        using var aes = new AesGcm(root.SealKey, tag.Length);
        aes.Encrypt(nonce, plain, cipher, tag);
        CryptographicOperations.ZeroMemory(plain);
        return [.. nonce, .. tag, .. cipher];
    }

    private byte[] Open(byte[] sealedKey)
    {
        var nonceSize = AesGcm.NonceByteSizes.MaxSize;
        var tagSize = AesGcm.TagByteSizes.MaxSize;
        var plain = new byte[sealedKey.Length - nonceSize - tagSize];
        using var aes = new AesGcm(root.SealKey, tagSize);
        aes.Decrypt(sealedKey.AsSpan(0, nonceSize), sealedKey.AsSpan(nonceSize + tagSize), sealedKey.AsSpan(nonceSize, tagSize), plain);
        return plain;
    }

    public void Dispose()
    {
        _lock.Dispose();
        foreach (var key in _keys.Values) key.ECDsa.Dispose();
    }
}
