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
/// configuration or the key file); a rotated key, and every RSA key (AUTH-73), is kept sealed with a key derived from the root.</summary>
internal sealed record KeyRow(string Kid, byte[]? PrivateKey, DateTimeOffset CreatedAt, DateTimeOffset ActiveFrom, string Alg);

/// <summary>AUTH-73: the two algorithms of ID tokens. RS256 is OpenID Connect's default; ES256 is Dalan's first.</summary>
internal static class IdTokenAlgs
{
    public const string Rs256 = SecurityAlgorithms.RsaSha256;
    public const string Es256 = SecurityAlgorithms.EcdsaSha256;

    /// <summary>RS256 first: what discovery lists and what a new client gets.</summary>
    public static readonly string[] All = [Rs256, Es256];

    /// <summary>The exact name (case counts), or null.</summary>
    public static string? Parse(string? name) => All.FirstOrDefault(alg => string.Equals(alg, name, StringComparison.Ordinal));
}

/// <summary>
/// AUTH-65: the keys that sign ID tokens. The root key (<see cref="OAuthKey"/>) signs first and keeps the <c>sub</c> key and
/// Dalan's own session tokens, so rotation changes neither. Every <c>Identity:OAuthKeyRotateDays</c> a new key is made and
/// published at once; it signs only after <c>Identity:OAuthKeyPublishHours</c>, so every client has seen it in the JWKS. A key
/// that stopped signing stays in the JWKS <c>Identity:OAuthKeyKeepDays</c>, so its tokens still check. The JWKS never has a
/// private part. AUTH-73: RSA keys (RS256) live beside the EC keys, made at the first start and rotated the same way; each
/// algorithm has its own key that signs now.
/// </summary>
internal sealed class SigningKeys(
    OAuthKey root, IDbContextFactory<IdentityDb> dbFactory, IOptionsMonitor<IdentityOptions> options, TimeProvider time) : IDisposable
{
    private const int RsaBits = 2048;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<string, AsymmetricSecurityKey> _keys = [];
    private List<KeyRow>? _rows;
    private DateTimeOffset _readAt;

    /// <summary>The key of this algorithm that signs now.</summary>
    public async Task<SecurityKey> CurrentAsync(string alg, CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(cancellationToken);
        var now = time.GetUtcNow();
        var current = rows.Where(r => r.Alg == alg && r.ActiveFrom <= now).MaxBy(r => r.ActiveFrom)!;
        return Key(current);
    }

    /// <summary>The public keys: of each algorithm the one that signs, the next one, and those that stopped less than KeepDays ago.</summary>
    public async Task<JwksJson> JwksAsync(CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(cancellationToken);
        return new JwksJson([.. Published(rows).Select(row => OAuthKey.Jwk(Key(row)))]);
    }

    /// <summary>AUTH-64: the published keys, to check an ID token Dalan gave (a logout hint).</summary>
    public async Task<IReadOnlyList<SecurityKey>> ValidationKeysAsync(CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(cancellationToken);
        return [.. Published(rows).Select(Key)];
    }

    private IEnumerable<KeyRow> Published(List<KeyRow> rows) => IdTokenAlgs.All.SelectMany(alg => Published(rows, alg));

    private IEnumerable<KeyRow> Published(List<KeyRow> rows, string alg)
    {
        var now = time.GetUtcNow();
        var keep = TimeSpan.FromDays(options.CurrentValue.OAuthKeyKeepDays);
        var ordered = rows.Where(r => r.Alg == alg).OrderBy(r => r.ActiveFrom).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            // A key stops signing when the next key that already signs starts.
            var next = ordered.Skip(i + 1).FirstOrDefault(r => r.ActiveFrom <= now);
            if (next is null || next.ActiveFrom + keep > now) yield return ordered[i];
        }
    }

    /// <summary>The rows, read again each minute; the root row and the first RSA key are made at the first start; a due rotation is made here.</summary>
    private async Task<List<KeyRow>> RowsAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (_rows is { } cached && now - _readAt < TimeSpan.FromMinutes(1) && !IdTokenAlgs.All.Any(alg => Due(cached, alg, now))) return cached;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var rows = await ReadAsync(db, cancellationToken);
            if (!rows.Any(r => r.Kid == root.Kid))
            {
                // The first start with this rule (or a root key the admin replaced): it signs at once, as before. A replaced root
                // is gone from this server, and every sealed key was sealed with a key derived from it, so they all go.
                await db.Database.ExecuteSqlAsync($"""
                    DELETE FROM identity.oauth_keys;
                    INSERT INTO identity.oauth_keys (kid, private_key, created_at, active_from, alg) VALUES ({root.Kid}, NULL, {now}, {now}, 'ES256')
                    ON CONFLICT (kid) DO NOTHING;
                    """, cancellationToken);
                rows = await ReadAsync(db, cancellationToken);
            }

            // AUTH-73: the first RSA key signs at once (no client has seen an RSA key of this server yet).
            if (!rows.Any(r => r.Alg == IdTokenAlgs.Rs256))
            {
                await InsertAsync(db, IdTokenAlgs.Rs256, now, now, cancellationToken);
                rows = await ReadAsync(db, cancellationToken);
            }

            foreach (var alg in IdTokenAlgs.All.Where(alg => Due(rows, alg, now)).ToArray())
            {
                await InsertAsync(db, alg, now, now.AddHours(options.CurrentValue.OAuthKeyPublishHours), cancellationToken);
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

    /// <summary>A new key of this algorithm, sealed, published now and signing from <paramref name="activeFrom"/>.</summary>
    private async Task InsertAsync(IdentityDb db, string alg, DateTimeOffset now, DateTimeOffset activeFrom, CancellationToken cancellationToken)
    {
        string kid;
        byte[] sealedKey;
        if (alg == IdTokenAlgs.Rs256)
        {
            using var made = RSA.Create(RsaBits);
            kid = OAuthKey.Thumbprint(made.ExportParameters(includePrivateParameters: false));
            sealedKey = Seal(made.ExportPkcs8PrivateKey());
        }
        else
        {
            using var made = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            kid = OAuthKey.Thumbprint(made.ExportParameters(includePrivateParameters: false));
            sealedKey = Seal(made.ExportPkcs8PrivateKey());
        }

        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_keys (kid, private_key, created_at, active_from, alg) VALUES ({kid}, {sealedKey}, {now}, {activeFrom}, {alg})
            """, cancellationToken);
    }

    /// <summary>A new key of this algorithm is due when its newest one was made RotateDays ago (0 turns rotation off).</summary>
    private bool Due(List<KeyRow> rows, string alg, DateTimeOffset now)
    {
        var days = options.CurrentValue.OAuthKeyRotateDays;
        var mine = rows.Where(r => r.Alg == alg).ToList();
        return days > 0 && mine.Count > 0 && mine.Max(r => r.CreatedAt).AddDays(days) <= now;
    }

    private static async Task<List<KeyRow>> ReadAsync(IdentityDb db, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<KeyRow>($"SELECT kid, private_key, created_at, active_from, alg FROM identity.oauth_keys")
            .ToListAsync(cancellationToken);

    private AsymmetricSecurityKey Key(KeyRow row)
    {
        if (row.PrivateKey is null) return root.Kid == row.Kid ? root.Key : throw new InvalidOperationException("Unknown root key.");
        lock (_keys)
        {
            if (_keys.TryGetValue(row.Kid, out var known)) return known;
            AsymmetricSecurityKey key;
            if (row.Alg == IdTokenAlgs.Rs256)
            {
                var rsa = RSA.Create();
                rsa.ImportPkcs8PrivateKey(Open(row.PrivateKey), out _);
                key = new RsaSecurityKey(rsa) { KeyId = row.Kid };
            }
            else
            {
                var ecdsa = ECDsa.Create();
                ecdsa.ImportPkcs8PrivateKey(Open(row.PrivateKey), out _);
                key = new ECDsaSecurityKey(ecdsa) { KeyId = row.Kid };
            }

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
        foreach (var key in _keys.Values)
        {
            if (key is ECDsaSecurityKey ec) ec.ECDsa.Dispose();
            else if (key is RsaSecurityKey rsa) rsa.Rsa?.Dispose();
        }
    }
}
