using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Dalan.Identity.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.OAuth;

/// <summary>
/// AUTH-57, AUTH-58: <see cref="Policy"/> and <see cref="Methods"/> give null only for a value this server does not know (then
/// the client is refused). <see cref="MaxAuthAge"/> null: the server's <c>Identity:OAuthFreshProofSeconds</c>.
/// </summary>
internal sealed record ClientRow(
    string ClientId, long OwnerUserId, byte[] SecretHash, DateTimeOffset CreatedAt, string AccountPolicy, string MethodPolicy,
    int? MaxAuthAge)
{
    public global::Dalan.Identity.OAuth.AccountPolicy? Policy() => AccountPolicies.Parse(AccountPolicy);

    public global::Dalan.Identity.OAuth.MethodPolicy? Methods() => MethodPolicies.Parse(MethodPolicy);
}

internal sealed record ConsentRow(string ClientId, long OwnerUserId, string Scopes, bool Email, DateTimeOffset CreatedAt);

internal sealed record CodeRow(
    string ClientId, long UserId, string RedirectUri, string Challenge, string? Nonce, string Scopes, bool Email, bool Proxy,
    DateTimeOffset ExpiresAt, DateTimeOffset? UsedAt, DateTimeOffset? AuthTime, string? Amr, string? Acr);

/// <summary>AUTH-68: what the login of a code proved: its time, its <c>amr</c> and the method policy it met.</summary>
internal sealed record LoginProof(DateTimeOffset AuthTime, string[] Amr, MethodPolicy Met);

internal sealed record TokenRow(string ClientId, long UserId, string Scopes, bool Email);

/// <summary>AUTH-40 to AUTH-43: the clients, consents, codes and access tokens. Secrets, codes and tokens are kept only as hashes.</summary>
internal sealed class OAuthStore(IDbContextFactory<IdentityDb> dbFactory, IOptionsMonitor<IdentityOptions> options, TimeProvider time)
{
    /// <summary>256 random bits: long and random, so SHA-256 is enough to store it (like a bot token).</summary>
    public static string NewSecret() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static byte[] Hash(string secret) => SHA256.HashData(Encoding.UTF8.GetBytes(secret));

    public async Task<ClientRow?> FindClientAsync(string clientId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<ClientRow>($"""
            SELECT client_id, owner_user_id, secret_hash, created_at, account_policy, method_policy, max_auth_age FROM identity.oauth_clients WHERE client_id = {clientId}
            """).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<ClientRow>> ClientsOfAsync(long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<ClientRow>($"""
            SELECT client_id, owner_user_id, secret_hash, created_at, account_policy, method_policy, max_auth_age FROM identity.oauth_clients
            WHERE owner_user_id = {ownerUserId} ORDER BY client_id
            """).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Turns the client on. Null when it was already on for this owner; else the new secret. A row of an earlier owner of the
    /// name (the site was deleted and taken again) is replaced.
    /// </summary>
    public async Task<string?> TurnOnAsync(string clientId, long ownerUserId, CancellationToken cancellationToken)
    {
        var secret = NewSecret();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var changed = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_clients (client_id, owner_user_id, secret_hash, created_at)
            VALUES ({clientId}, {ownerUserId}, {Hash(secret)}, {time.GetUtcNow()})
            ON CONFLICT (client_id) DO UPDATE SET owner_user_id = EXCLUDED.owner_user_id, secret_hash = EXCLUDED.secret_hash,
                created_at = EXCLUDED.created_at, account_policy = DEFAULT,
                method_policy = DEFAULT, max_auth_age = NULL
            WHERE identity.oauth_clients.owner_user_id <> EXCLUDED.owner_user_id
            """, cancellationToken);
        return changed == 0 ? null : secret;
    }

    /// <summary>A new secret in place of the old one; null when the owner has no such client.</summary>
    public async Task<string?> NewSecretAsync(string clientId, long ownerUserId, CancellationToken cancellationToken)
    {
        var secret = NewSecret();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var changed = await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_clients SET secret_hash = {Hash(secret)}
            WHERE client_id = {clientId} AND owner_user_id = {ownerUserId}
            """, cancellationToken);
        return changed == 0 ? null : secret;
    }

    /// <summary>AUTH-57: the client's account policy; false when the owner has no such client.</summary>
    public async Task<bool> SetAccountPolicyAsync(string clientId, long ownerUserId, AccountPolicy policy, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_clients SET account_policy = {AccountPolicies.Name(policy)}
            WHERE client_id = {clientId} AND owner_user_id = {ownerUserId}
            """, cancellationToken) > 0;
    }

    /// <summary>AUTH-58: the client's method policy and max_auth_age (null: the server's value); false when the owner has no such client.</summary>
    public async Task<bool> SetMethodPolicyAsync(
        string clientId, long ownerUserId, MethodPolicy policy, int? maxAuthAge, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_clients SET method_policy = {MethodPolicies.Name(policy)}, max_auth_age = {maxAuthAge}
            WHERE client_id = {clientId} AND owner_user_id = {ownerUserId}
            """, cancellationToken) > 0;
    }

    public async Task<bool> TurnOffAsync(string clientId, long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.ExecuteSqlAsync(
            $"DELETE FROM identity.oauth_clients WHERE client_id = {clientId} AND owner_user_id = {ownerUserId}", cancellationToken) > 0;
    }

    public async Task<ConsentRow?> FindConsentAsync(long userId, string clientId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<ConsentRow>($"""
            SELECT client_id, owner_user_id, scopes, email, created_at FROM identity.oauth_consents
            WHERE user_id = {userId} AND client_id = {clientId}
            """).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<ConsentRow>> ConsentsOfAsync(long userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<ConsentRow>($"""
            SELECT client_id, owner_user_id, scopes, email, created_at FROM identity.oauth_consents
            WHERE user_id = {userId} ORDER BY created_at
            """).ToListAsync(cancellationToken);
    }

    public async Task SaveConsentAsync(long userId, string clientId, long ownerUserId, string scopes, bool email, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_consents (user_id, client_id, owner_user_id, scopes, email, created_at)
            VALUES ({userId}, {clientId}, {ownerUserId}, {scopes}, {email}, {time.GetUtcNow()})
            ON CONFLICT (user_id, client_id) DO UPDATE SET owner_user_id = EXCLUDED.owner_user_id, scopes = EXCLUDED.scopes,
                email = EXCLUDED.email, created_at = EXCLUDED.created_at
            """, cancellationToken);
    }

    public async Task<bool> RemoveConsentAsync(long userId, string clientId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.ExecuteSqlAsync(
            $"DELETE FROM identity.oauth_consents WHERE user_id = {userId} AND client_id = {clientId}", cancellationToken) > 0;
    }

    /// <summary>AUTH-41: a new one-use code. Old codes go at the same time.</summary>
    public async Task<string> NewCodeAsync(
        string clientId, long userId, string redirectUri, string challenge, string? nonce, string scopes, bool email, bool proxy,
        LoginProof? proof, CancellationToken cancellationToken)
    {
        var amr = proof is null ? null : string.Join(' ', proof.Amr);
        var acr = proof is null ? null : MethodPolicies.Name(proof.Met);
        var code = NewSecret();
        var now = time.GetUtcNow();
        var expires = now.AddSeconds(options.CurrentValue.OAuthCodeSeconds);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM identity.oauth_codes WHERE expires_at <= {now}", cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_codes (code_hash, client_id, user_id, redirect_uri, challenge, nonce, scopes, email, proxy, expires_at,
                auth_time, amr, acr)
            VALUES ({Hash(code)}, {clientId}, {userId}, {redirectUri}, {challenge}, {nonce}, {scopes}, {email}, {proxy}, {expires},
                {proof?.AuthTime}, {amr}, {acr})
            """, cancellationToken);
        return code;
    }

    public async Task<CodeRow?> FindCodeAsync(string code, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<CodeRow>($"""
            SELECT client_id, user_id, redirect_uri, challenge, nonce, scopes, email, proxy, expires_at, used_at, auth_time, amr, acr
            FROM identity.oauth_codes WHERE code_hash = {Hash(code)}
            """).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Spends the code: true only for the one call that finds it unused and in time. A code that comes again ends the tokens
    /// it gave (RFC 6749 section 4.1.2: it may have been stolen).
    /// </summary>
    public async Task<bool> SpendCodeAsync(string code, CancellationToken cancellationToken)
    {
        var hash = Hash(code);
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var spent = await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_codes SET used_at = {now} WHERE code_hash = {hash} AND used_at IS NULL AND expires_at > {now}
            """, cancellationToken);
        if (spent == 0) await db.Database.ExecuteSqlAsync($"DELETE FROM identity.oauth_tokens WHERE code_hash = {hash}", cancellationToken);
        return spent == 1;
    }

    /// <summary>AUTH-42: a new access token for /oauth/userinfo. Old tokens go at the same time.</summary>
    public async Task<string> NewTokenAsync(string code, CodeRow row, CancellationToken cancellationToken)
    {
        var token = NewSecret();
        var now = time.GetUtcNow();
        var expires = now.AddMinutes(options.CurrentValue.OAuthTokenMinutes);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM identity.oauth_tokens WHERE expires_at <= {now}", cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_tokens (token_hash, code_hash, client_id, user_id, scopes, email, expires_at)
            VALUES ({Hash(token)}, {Hash(code)}, {row.ClientId}, {row.UserId}, {row.Scopes}, {row.Email}, {expires})
            """, cancellationToken);
        return token;
    }

    public async Task<TokenRow?> FindTokenAsync(string token, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<TokenRow>($"""
            SELECT client_id, user_id, scopes, email FROM identity.oauth_tokens
            WHERE token_hash = {Hash(token)} AND expires_at > {time.GetUtcNow()}
            """).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// AUTH-59, AUTH-69: the row of one authorize request (made at its first post): when it started. The key is a hash of the
    /// client, return address, state and PKCE challenge, so a login in between keeps the same row.
    /// </summary>
    public async Task<DateTimeOffset> StartRequestAsync(byte[] key, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var expires = now.AddMinutes(options.CurrentValue.OAuthRequestMinutes);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM identity.oauth_requests WHERE expires_at <= {now}", cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_requests (key_hash, started_at, expires_at) VALUES ({key}, {now}, {expires})
            ON CONFLICT (key_hash) DO NOTHING
            """, cancellationToken);
        return await db.Database.SqlQuery<DateTimeOffset>($"""
            SELECT started_at AS "Value" FROM identity.oauth_requests WHERE key_hash = {key}
            """).FirstAsync(cancellationToken);
    }

    /// <summary>
    /// AUTH-69: counts one more round of a step of the request. The same step asked again is a failed round; another step
    /// starts its own count at 0. Returns the failed rounds of this step.
    /// </summary>
    public async Task<int> StepRoundAsync(byte[] key, string step, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // ToList, not First: EF must not wrap an UPDATE in a SELECT.
        var rounds = await db.Database.SqlQuery<int>($"""
            UPDATE identity.oauth_requests
            SET rounds = CASE WHEN step IS NOT DISTINCT FROM {step} THEN rounds + 1 ELSE 0 END, step = {step}
            WHERE key_hash = {key}
            RETURNING rounds AS "Value"
            """).ToListAsync(cancellationToken);
        return rounds.FirstOrDefault();
    }

    /// <summary>The request ended (a code or an error went back to the app).</summary>
    public async Task EndRequestAsync(byte[] key, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM identity.oauth_requests WHERE key_hash = {key}", cancellationToken);
    }

    /// <summary>The key of an authorize request.</summary>
    public static byte[] RequestKey(string clientId, string redirectUri, string? state, string challenge) =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"{clientId}\n{redirectUri}\n{state}\n{challenge}"));
}
