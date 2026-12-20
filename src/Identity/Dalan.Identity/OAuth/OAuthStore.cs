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
    int? MaxAuthAge, bool PhoneAllowed, string Kind, string ClientType, string? Name, string? Description, string[] RedirectUris,
    string[] PostLogoutRedirectUris, string[]? AllowedScopes, bool HasLogo, string IdTokenAlg)
{
    /// <summary>AUTH-56: an app that is not a Dalan site (its own row is enough; no site is asked).</summary>
    public bool IsApp => Kind == OAuthApps.App;

    /// <summary>AUTH-56: a public app has no secret; PKCE alone binds its code.</summary>
    public bool IsPublic => ClientType == OAuthApps.Public;

    /// <summary>AUTH-56: the scopes this client may get (a site client: every scope Dalan knows).</summary>
    public string[] Allowed => AllowedScopes ?? Scopes.All;

    public global::Dalan.Identity.OAuth.AccountPolicy? Policy() => AccountPolicies.Parse(AccountPolicy);

    public global::Dalan.Identity.OAuth.MethodPolicy? Methods() => MethodPolicies.Parse(MethodPolicy);
}

/// <summary>AUTH-43, AUTH-61: what the user allowed a client: the scopes and the two ticks (email, phone).</summary>
internal sealed record ConsentRow(string ClientId, long OwnerUserId, string Scopes, bool Email, DateTimeOffset CreatedAt, bool Phone);

internal sealed record CodeRow(
    string ClientId, long UserId, string RedirectUri, string Challenge, string? Nonce, string Scopes, bool Email, bool Proxy,
    DateTimeOffset ExpiresAt, DateTimeOffset? UsedAt, DateTimeOffset? AuthTime, string? Amr, string? Acr, bool Phone, string? AskedAccount);

/// <summary>AUTH-68: what the login of a code proved: its time, its <c>amr</c> and the method policy it met.</summary>
internal sealed record LoginProof(DateTimeOffset AuthTime, string[] Amr, MethodPolicy Met);

/// <summary>AUTH-42, AUTH-61, AUTH-70: an access token: its client, user, scopes, ticks and the method policy its login met.</summary>
internal sealed record TokenRow(string ClientId, long UserId, string Scopes, bool Email, bool Phone, string? Acr, string? AskedAccount);

/// <summary>
/// AUTH-62: one refresh token. <see cref="CodeHash"/> is its family: every token made from one code. It keeps the login's
/// <c>auth_time</c>, <c>amr</c> and met policy; a refresh is never a new login.
/// </summary>
internal sealed record RefreshRow(
    byte[] CodeHash, string ClientId, long UserId, string Scopes, bool Email, bool Phone, DateTimeOffset? AuthTime, string? Amr,
    string? Acr, DateTimeOffset ExpiresAt, DateTimeOffset? UsedAt, string? AskedAccount);

/// <summary>AUTH-62: what a refresh token gave: the row (rotated), or why not.</summary>
internal enum RefreshUse
{
    Spent,
    Unknown,
    OtherClient,
    Expired,
    Replayed,

    /// <summary>The caller's check refused it (a wider scope); it was not spent.</summary>
    Refused,
}

/// <summary>AUTH-40 to AUTH-43: the clients, consents, codes and access tokens. Secrets, codes and tokens are kept only as hashes.</summary>
internal sealed class OAuthStore(IDbContextFactory<IdentityDb> dbFactory, IOptionsMonitor<IdentityOptions> options, TimeProvider time)
{
    /// <summary>256 random bits: long and random, so SHA-256 is enough to store it (like a bot token).</summary>
    public static string NewSecret() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static byte[] Hash(string secret) => SHA256.HashData(Encoding.UTF8.GetBytes(secret));

    // AUTH-76: prepend and trim under the same row lock, even for simultaneous calls. Never carry a site's
    // history across a change of owner. The row's normal projections never read the array.
    public async Task RecordSignInAsync(ClientRow client, SignInJson entry, CancellationToken cancellationToken)
    {
        var keep = options.CurrentValue.OAuthSignInLog;
        if (keep <= 0) return;
        var item = System.Text.Json.JsonSerializer.Serialize(entry, AuthJson.Options);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_clients SET sign_ins = array_prepend({item}, sign_ins[1:({keep - 1})])
            WHERE client_id = {client.ClientId} AND owner_user_id = {client.OwnerUserId} AND created_at = {client.CreatedAt}
            """, cancellationToken);
    }

    public async Task<SignInJson[]> SignInsAsync(ClientRow client, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entries = await db.Database.SqlQuery<string>($"""
            SELECT unnest(sign_ins[1:({options.CurrentValue.OAuthSignInLog})]) AS "Value"
            FROM identity.oauth_clients WHERE client_id = {client.ClientId} AND owner_user_id = {client.OwnerUserId}
            """).ToListAsync(cancellationToken);
        return [.. entries.Select(item => System.Text.Json.JsonSerializer.Deserialize<SignInJson>(item, AuthJson.Options)!)];
    }

    public async Task<ClientRow?> FindClientAsync(string clientId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<ClientRow>($"""
            SELECT client_id, owner_user_id, secret_hash, created_at, account_policy, method_policy, max_auth_age, phone_allowed, kind,
                client_type, name, description, redirect_uris, post_logout_redirect_uris, allowed_scopes, logo IS NOT NULL AS has_logo,
                id_token_alg
            FROM identity.oauth_clients WHERE client_id = {clientId}
            """).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<ClientRow>> ClientsOfAsync(long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<ClientRow>($"""
            SELECT client_id, owner_user_id, secret_hash, created_at, account_policy, method_policy, max_auth_age, phone_allowed, kind,
                client_type, name, description, redirect_uris, post_logout_redirect_uris, allowed_scopes, logo IS NOT NULL AS has_logo,
                id_token_alg
            FROM identity.oauth_clients
            WHERE owner_user_id = {ownerUserId} AND kind = 'site' ORDER BY client_id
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
                method_policy = DEFAULT, max_auth_age = NULL, phone_allowed = DEFAULT, id_token_alg = DEFAULT, sign_ins = DEFAULT
            WHERE identity.oauth_clients.owner_user_id <> EXCLUDED.owner_user_id AND identity.oauth_clients.kind = 'site'
            """, cancellationToken);
        if (changed == 0) return null;
        // AUTH-63: a name taken again by a new owner starts with no tokens of the old one.
        await EndClientTokensAsync(db, clientId, cancellationToken);
        return secret;
    }

    /// <summary>A new secret in place of the old one; null when the owner has no such client.</summary>
    public async Task<string?> NewSecretAsync(string clientId, long ownerUserId, CancellationToken cancellationToken)
    {
        var secret = NewSecret();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var changed = await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_clients SET secret_hash = {Hash(secret)}
            WHERE client_id = {clientId} AND owner_user_id = {ownerUserId} AND client_type = 'confidential'
            """, cancellationToken);
        return changed == 0 ? null : secret;
    }

    /// <summary>CLI-190, AUTH-67: all dashboard rules and the withdrawal of phone access take effect together.</summary>
    public async Task<bool> SetRulesAsync(string clientId, long ownerUserId, AccountPolicy account, MethodPolicy method,
        int? maxAuthAge, bool phone, string? idTokenAlg, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var changed = await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_clients SET account_policy = {AccountPolicies.Name(account)},
                method_policy = {MethodPolicies.Name(method)}, max_auth_age = {maxAuthAge}, phone_allowed = {phone},
                id_token_alg = COALESCE(CAST({idTokenAlg} AS text), id_token_alg)
            WHERE client_id = {clientId} AND owner_user_id = {ownerUserId}
            """, cancellationToken);
        if (changed == 0) return false;
        if (!phone) await WithdrawPhoneAsync(db, clientId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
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

    /// <summary>AUTH-61: whether the client may ask for the phone (scope <c>phone</c>); false when the owner has no such client.</summary>
    public async Task<bool> SetPhoneAllowedAsync(string clientId, long ownerUserId, bool allowed, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var changed = await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_clients SET phone_allowed = {allowed} WHERE client_id = {clientId} AND owner_user_id = {ownerUserId}
            """, cancellationToken) > 0;
        // AUTH-63: turned off, the phone stops at once; a refresh checks the switch too.
        if (changed && !allowed) await WithdrawPhoneAsync(db, clientId, cancellationToken);

        return changed;
    }

    private static Task<int> WithdrawPhoneAsync(IdentityDb db, string clientId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"UPDATE identity.oauth_tokens SET phone = false WHERE client_id = {clientId} AND phone", cancellationToken);

    /// <summary>AUTH-63: turning a client off ends every code and token it holds at once.</summary>
    public async Task<bool> TurnOffAsync(string clientId, long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var off = await db.Database.ExecuteSqlAsync(
            $"DELETE FROM identity.oauth_clients WHERE client_id = {clientId} AND owner_user_id = {ownerUserId} AND kind = 'site'",
            cancellationToken) > 0;
        if (off) await EndClientTokensAsync(db, clientId, cancellationToken);
        return off;
    }

    private static async Task EndClientTokensAsync(IdentityDb db, string clientId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync($"""
            DELETE FROM identity.oauth_codes WHERE client_id = {clientId};
            DELETE FROM identity.oauth_tokens WHERE client_id = {clientId};
            DELETE FROM identity.oauth_refresh_tokens WHERE client_id = {clientId};
            """, cancellationToken);

    /// <summary>AUTH-63: a suspended account: every code and token of every client ends at once.</summary>
    public static async Task EndUserTokensAsync(IdentityDb db, long userId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync($"""
            DELETE FROM identity.oauth_codes WHERE user_id = {userId};
            DELETE FROM identity.oauth_tokens WHERE user_id = {userId};
            DELETE FROM identity.oauth_refresh_tokens WHERE user_id = {userId};
            """, cancellationToken);

    public async Task<ConsentRow?> FindConsentAsync(long userId, string clientId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<ConsentRow>($"""
            SELECT client_id, owner_user_id, scopes, email, created_at, phone FROM identity.oauth_consents
            WHERE user_id = {userId} AND client_id = {clientId}
            """).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<ConsentRow>> ConsentsOfAsync(long userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<ConsentRow>($"""
            SELECT client_id, owner_user_id, scopes, email, created_at, phone FROM identity.oauth_consents
            WHERE user_id = {userId} ORDER BY created_at
            """).ToListAsync(cancellationToken);
    }

    public async Task SaveConsentAsync(
        long userId, string clientId, long ownerUserId, string scopes, bool email, bool phone, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_consents (user_id, client_id, owner_user_id, scopes, email, phone, created_at)
            VALUES ({userId}, {clientId}, {ownerUserId}, {scopes}, {email}, {phone}, {time.GetUtcNow()})
            ON CONFLICT (user_id, client_id) DO UPDATE SET owner_user_id = EXCLUDED.owner_user_id, scopes = EXCLUDED.scopes,
                email = EXCLUDED.email, phone = EXCLUDED.phone, created_at = EXCLUDED.created_at
            """, cancellationToken);
    }

    /// <summary>AUTH-43, AUTH-63: removing a site ends every code and token it holds for this user at once.</summary>
    public async Task<bool> RemoveConsentAsync(long userId, string clientId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var removed = await db.Database.ExecuteSqlAsync(
            $"DELETE FROM identity.oauth_consents WHERE user_id = {userId} AND client_id = {clientId}", cancellationToken) > 0;
        await db.Database.ExecuteSqlAsync($"""
            DELETE FROM identity.oauth_codes WHERE user_id = {userId} AND client_id = {clientId};
            DELETE FROM identity.oauth_tokens WHERE user_id = {userId} AND client_id = {clientId};
            DELETE FROM identity.oauth_refresh_tokens WHERE user_id = {userId} AND client_id = {clientId};
            """, cancellationToken);
        return removed;
    }

    /// <summary>AUTH-41: a new one-use code. Old codes go at the same time.</summary>
    public async Task<string> NewCodeAsync(
        string clientId, long userId, string redirectUri, string challenge, string? nonce, string scopes, bool email, bool phone, bool proxy,
        LoginProof? proof, string? askedAccount, CancellationToken cancellationToken)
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
                auth_time, amr, acr, phone, asked_account)
            VALUES ({Hash(code)}, {clientId}, {userId}, {redirectUri}, {challenge}, {nonce}, {scopes}, {email}, {proxy}, {expires},
                {proof?.AuthTime}, {amr}, {acr}, {phone}, {askedAccount})
            """, cancellationToken);
        return code;
    }

    public async Task<CodeRow?> FindCodeAsync(string code, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<CodeRow>($"""
            SELECT client_id, user_id, redirect_uri, challenge, nonce, scopes, email, proxy, expires_at, used_at, auth_time, amr, acr, phone,
                asked_account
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
        if (spent == 0) await EndFamilyAsync(db, hash, cancellationToken);
        return spent == 1;
    }

    /// <summary>AUTH-62, AUTH-63: every access and refresh token made from one code ends.</summary>
    private static async Task EndFamilyAsync(IdentityDb db, byte[] codeHash, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync($"""
            DELETE FROM identity.oauth_tokens WHERE code_hash = {codeHash};
            DELETE FROM identity.oauth_refresh_tokens WHERE code_hash = {codeHash};
            """, cancellationToken);

    /// <summary>
    /// AUTH-42: a new access token for /oauth/userinfo, in the family of <paramref name="codeHash"/>. AUTH-70: it keeps the
    /// method policy its login met. Old tokens go at the same time.
    /// </summary>
    public async Task<string> NewTokenAsync(
        byte[] codeHash, string clientId, long userId, string scopes, bool email, bool phone, string? acr, string? askedAccount,
        CancellationToken cancellationToken)
    {
        var token = NewSecret();
        var now = time.GetUtcNow();
        var expires = now.AddMinutes(options.CurrentValue.OAuthTokenMinutes);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM identity.oauth_tokens WHERE expires_at <= {now}", cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_tokens (token_hash, code_hash, client_id, user_id, scopes, email, phone, acr, expires_at, asked_account)
            VALUES ({Hash(token)}, {codeHash}, {clientId}, {userId}, {scopes}, {email}, {phone}, {acr}, {expires}, {askedAccount})
            """, cancellationToken);
        return token;
    }

    public async Task<TokenRow?> FindTokenAsync(string token, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<TokenRow>($"""
            SELECT client_id, user_id, scopes, email, phone, acr, asked_account FROM identity.oauth_tokens
            WHERE token_hash = {Hash(token)} AND expires_at > {time.GetUtcNow()}
            """).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// AUTH-62: a new refresh token in the family of <paramref name="codeHash"/>. Its end is <paramref name="expiresAt"/>: the
    /// family lives <c>Identity:OAuthRefreshDays</c> from its login, and a rotation never makes it longer. Old rows go too.
    /// </summary>
    public async Task<string> NewRefreshAsync(
        byte[] codeHash, string clientId, long userId, string scopes, bool email, bool phone, DateTimeOffset? authTime, string? amr,
        string? acr, DateTimeOffset expiresAt, string? askedAccount, CancellationToken cancellationToken)
    {
        var token = NewSecret();
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM identity.oauth_refresh_tokens WHERE expires_at <= {now}", cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_refresh_tokens (token_hash, code_hash, client_id, user_id, scopes, email, phone, auth_time, amr, acr,
                created_at, expires_at, asked_account)
            VALUES ({Hash(token)}, {codeHash}, {clientId}, {userId}, {scopes}, {email}, {phone}, {authTime}, {amr}, {acr}, {now}, {expiresAt},
                {askedAccount})
            """, cancellationToken);
        return token;
    }

    /// <summary>The end of a new refresh family: <c>Identity:OAuthRefreshDays</c> from now.</summary>
    public DateTimeOffset RefreshEnd() => time.GetUtcNow().AddDays(options.CurrentValue.OAuthRefreshDays);

    /// <summary>
    /// AUTH-62: spends a refresh token of <paramref name="clientId"/>: only one call gets the row. A token that was already
    /// spent comes again: it was copied, so its whole family ends (RFC 9700 4.14.2). Another client's token is refused and
    /// left as it is.
    /// </summary>
    public async Task<(RefreshUse Use, RefreshRow? Row)> UseRefreshAsync(
        string token, string clientId, Func<RefreshRow, bool> accept, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.Database.SqlQuery<RefreshRow>($"""
            SELECT code_hash, client_id, user_id, scopes, email, phone, auth_time, amr, acr, expires_at, used_at, asked_account
            FROM identity.oauth_refresh_tokens WHERE token_hash = {hash}
            """).FirstOrDefaultAsync(cancellationToken);
        if (row is null) return (RefreshUse.Unknown, null);
        if (row.ClientId != clientId) return (RefreshUse.OtherClient, null);
        if (row.ExpiresAt <= now) return (RefreshUse.Expired, null);
        if (row.UsedAt is null && !accept(row)) return (RefreshUse.Refused, null);
        var spent = row.UsedAt is null && await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_refresh_tokens SET used_at = {now} WHERE token_hash = {hash} AND used_at IS NULL
            """, cancellationToken) == 1;
        if (spent) return (RefreshUse.Spent, row);
        await EndFamilyAsync(db, row.CodeHash, cancellationToken);
        return (RefreshUse.Replayed, null);
    }

    /// <summary>
    /// AUTH-63 (RFC 7009): ends a token of <paramref name="clientId"/>. A refresh token ends its whole family and its access
    /// tokens; an access token ends alone. Unknown, or another client's: nothing changes (the caller answers 200 anyway).
    /// </summary>
    public async Task<bool> RevokeAsync(string token, string clientId, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var family = await db.Database.SqlQuery<byte[]>($"""
            SELECT code_hash AS "Value" FROM identity.oauth_refresh_tokens WHERE token_hash = {hash} AND client_id = {clientId}
            """).FirstOrDefaultAsync(cancellationToken);
        if (family is not null)
        {
            await EndFamilyAsync(db, family, cancellationToken);
            return true;
        }

        return await db.Database.ExecuteSqlAsync(
            $"DELETE FROM identity.oauth_tokens WHERE token_hash = {hash} AND client_id = {clientId}", cancellationToken) > 0;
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

    /// <summary>AUTH-56: <c>dln_</c> and 22 base64url characters (128 random bits).</summary>
    public static string NewAppId() => OAuthApps.IdPrefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));

    /// <summary>
    /// AUTH-56: a new app of <paramref name="ownerUserId"/>: its id and, for a confidential app, its secret (once). Null when
    /// the owner has <paramref name="maxApps"/> apps already.
    /// </summary>
    public async Task<(string ClientId, string? Secret)?> CreateAppAsync(
        long ownerUserId, AppFields fields, bool isPublic, int maxApps, CancellationToken cancellationToken)
    {
        var clientId = NewAppId();
        var secret = isPublic ? null : NewSecret();
        // A public app keeps an empty hash: no secret ever matches it.
        byte[] hash = secret is null ? [] : Hash(secret);
        var type = isPublic ? OAuthApps.Public : OAuthApps.Confidential;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var made = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.oauth_clients (client_id, owner_user_id, secret_hash, created_at, kind, client_type, name, description,
                redirect_uris, post_logout_redirect_uris, allowed_scopes)
            SELECT {clientId}, {ownerUserId}, {hash}, {time.GetUtcNow()}, 'app', {type}, {fields.Name}, CAST({fields.Description} AS text),
                {fields.RedirectUris}, {fields.PostLogoutRedirectUris}, {fields.Scopes}
            WHERE (SELECT count(*) FROM identity.oauth_clients WHERE owner_user_id = {ownerUserId} AND kind = 'app') < {maxApps}
            """, cancellationToken);
        return made == 0 ? null : (clientId, secret);
    }

    public async Task<List<ClientRow>> AppsOfAsync(long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<ClientRow>($"""
            SELECT client_id, owner_user_id, secret_hash, created_at, account_policy, method_policy, max_auth_age, phone_allowed, kind,
                client_type, name, description, redirect_uris, post_logout_redirect_uris, allowed_scopes, logo IS NOT NULL AS has_logo,
                id_token_alg
            FROM identity.oauth_clients WHERE owner_user_id = {ownerUserId} AND kind = 'app' ORDER BY created_at, client_id
            """).ToListAsync(cancellationToken);
    }

    /// <summary>AUTH-56: the owner's app, or null (another owner's app is as if it did not exist).</summary>
    public async Task<ClientRow?> AppOfAsync(string clientId, long ownerUserId, CancellationToken cancellationToken) =>
        await FindClientAsync(clientId, cancellationToken) is { IsApp: true } app && app.OwnerUserId == ownerUserId ? app : null;

    /// <summary>AUTH-56: new name, description, addresses and scopes; false when the owner has no such app.</summary>
    public async Task<bool> EditAppAsync(string clientId, long ownerUserId, AppFields fields, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_clients SET name = {fields.Name}, description = {fields.Description}, redirect_uris = {fields.RedirectUris},
                post_logout_redirect_uris = {fields.PostLogoutRedirectUris}, allowed_scopes = {fields.Scopes}
            WHERE client_id = {clientId} AND owner_user_id = {ownerUserId} AND kind = 'app'
            """, cancellationToken) > 0;
    }

    /// <summary>AUTH-56, AUTH-63: the app goes, and with it every consent, code and token it had, at once.</summary>
    public async Task<bool> DeleteAppAsync(string clientId, long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var gone = await db.Database.ExecuteSqlAsync(
            $"DELETE FROM identity.oauth_clients WHERE client_id = {clientId} AND owner_user_id = {ownerUserId} AND kind = 'app'",
            cancellationToken) > 0;
        if (!gone) return false;
        await db.Database.ExecuteSqlAsync($"DELETE FROM identity.oauth_consents WHERE client_id = {clientId}", cancellationToken);
        await EndClientTokensAsync(db, clientId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>AUTH-56: sets (or with null, removes) the app's logo; false when the owner has no such app.</summary>
    public async Task<bool> SetLogoAsync(string clientId, long ownerUserId, LogoRow? logo, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.ExecuteSqlAsync($"""
            UPDATE identity.oauth_clients SET logo = {logo?.Logo}, logo_type = {logo?.LogoType}
            WHERE client_id = {clientId} AND owner_user_id = {ownerUserId} AND kind = 'app'
            """, cancellationToken) > 0;
    }

    public async Task<LogoRow?> LogoAsync(string clientId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQuery<LogoRow>($"""
            SELECT logo, logo_type FROM identity.oauth_clients WHERE client_id = {clientId} AND kind = 'app' AND logo IS NOT NULL
            """).FirstOrDefaultAsync(cancellationToken);
    }
}
