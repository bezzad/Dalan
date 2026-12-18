using System.Buffers.Text;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using Dalan.Identity.Data;
using Dalan.Identity.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dalan.Identity.Sessions;

/// <summary>
/// AUTH-03: a session is an ES256 JWT in a cookie that JavaScript cannot read.
/// AUTH-08 to AUTH-10: a refresh token in a second cookie renews it, and is replaced on every use.
/// </summary>
internal sealed class SessionTokens(
    SessionKey key,
    IOptionsMonitor<IdentityOptions> options,
    TimeProvider time,
    IDbContextFactory<IdentityDb> dbFactory,
    SuspendedUsers suspendedUsers,
    SecurityLog log,
    DalanAlerts alerts)
{
    /// <summary>The "__Host-" prefix makes the browser refuse the cookie without Secure or with a Domain.</summary>
    public const string CookieName = "__Host-dalan_session";

    public const string RefreshCookieName = "__Host-dalan_refresh";

    /// <summary>The claim that holds the user id.</summary>
    public const string UserIdClaim = "sub";

    /// <summary>The claim that says how the session started: "sms", "email", "github", "pwd" or "dev".</summary>
    public const string MethodClaim = "amr";

    public const string BySms = "sms";
    public const string ByEmail = "email";
    public const string ByGitHub = "github";
    public const string ByGoogle = "google";
    public const string ByPassword = "pwd";
    public const string ByDevLogin = "dev";

    /// <summary>AUTH-68: the second factor, kept in the session's proof log only (never the session's own method).</summary>
    public const string ByTotp = "totp";

    /// <summary>AUTH-68: a recovery code given in place of the TOTP code (RFC 8176 "otp").</summary>
    public const string ByRecoveryCode = "otp";

    /// <summary>
    /// Starts a session on this device: one row, two cookies. Every kind of login ends here. AUTH-68: the login's method, and
    /// the second factor when one was given, go into the session's proof log at this time.
    /// </summary>
    public Task SignInAsync(HttpContext http, long userId, string method, string? secondFactor = null)
    {
        var now = time.GetUtcNow();
        List<SessionProof> proofs = [new(method, now)];
        if (secondFactor is not null) proofs.Add(new SessionProof(secondFactor, now));
        return SignInAsync(http, userId, method, proofs);
    }

    /// <summary>A session with proofs made before it (a merge keeps the proofs of the session it replaces, AUTH-68).</summary>
    public async Task SignInAsync(HttpContext http, long userId, string method, IReadOnlyCollection<SessionProof> proofs)
    {
        var now = time.GetUtcNow();
        var refreshToken = NewRefreshToken();
        var replaced = RefreshHash(http);
        var (browser, os) = UserAgent.Parse(http.Request.Headers.UserAgent);

        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        // Rows of no more use: the user's ended sessions, and the session this browser had until now.
        await db.Sessions
            .Where(s => (s.UserId == userId && s.ExpiresAt <= now) || (replaced != null && s.TokenHash == replaced))
            .ExecuteDeleteAsync(http.RequestAborted);
        var session = new Session
        {
            UserId = userId,
            TokenHash = Hash(refreshToken),
            Method = method,
            CreatedAt = now,
            RotatedAt = now,
            ExpiresAt = now + RefreshLifetime,
            Browser = browser,
            Os = os,
            Address = Address(http),
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync(http.RequestAborted);
        await SessionProofs.AddAsync(db, session.Id, proofs, http.RequestAborted);

        SetCookies(http, userId, method, refreshToken);
        log.Login(userId, method);
        // NTF-17: a login from a browser this user never used sends an alert; a normal login sends nothing.
        if (await alerts.LearnDeviceAsync(http, userId))
        {
            var device = string.Join(", ", new[] { browser, os, Address(http)?.ToString() ?? "" }.Where(part => part.Length > 0));
            await alerts.SendAsync(userId, DalanAlerts.Kind.NewDevice, device, http.RequestAborted);
        }
    }

    /// <summary>AUTH-09: swaps the refresh token for a new one and gives a new session token. False: log in again.</summary>
    public async Task<bool> RefreshAsync(HttpContext http)
    {
        if (RefreshHash(http) is not { } current) return false;

        var now = time.GetUtcNow();
        var expires = now + RefreshLifetime;
        var refreshToken = NewRefreshToken();
        var next = Hash(refreshToken);
        var address = Address(http);

        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        // One statement, so of two calls with the same token only one can win.
        var swapped = await db.Sessions
            .Where(s => s.TokenHash == current && s.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set
                .SetProperty(s => s.PreviousHash, s => s.TokenHash)
                .SetProperty(s => s.TokenHash, next)
                .SetProperty(s => s.RotatedAt, now)
                .SetProperty(s => s.ExpiresAt, expires)
                .SetProperty(s => s.Address, address), http.RequestAborted);

        if (swapped == 0)
        {
            // AUTH-10: a token that was already replaced. After the grace time it means a copy exists: end the session.
            var grace = now.AddSeconds(-options.CurrentValue.RefreshReuseGraceSeconds);
            var ended = await db.Sessions
                .Where(s => s.PreviousHash == current && s.RotatedAt <= grace)
                .ExecuteDeleteAsync(http.RequestAborted);
            if (ended > 0) log.RefreshReuse();
            // The cookies stay as they are: another tab may have just received new ones.
            return false;
        }

        var session = await db.Sessions.Where(s => s.TokenHash == next)
            .Select(s => new { s.UserId, s.Method })
            .FirstAsync(http.RequestAborted);
        SetCookies(http, session.UserId, session.Method, refreshToken);
        return true;
    }

    /// <summary>AUTH-05: ends this device's session and removes both cookies.</summary>
    public async Task SignOutAsync(HttpContext http)
    {
        if (RefreshHash(http) is { } current)
        {
            await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
            await db.Sessions.Where(s => s.TokenHash == current).ExecuteDeleteAsync(http.RequestAborted);
        }

        DeleteCookies(http);
    }

    /// <summary>
    /// AUTH-13, AUTH-35: ends every session of the user except the one of this browser, and forgets the other trusted
    /// browsers (AUTH-44). Returns how many sessions ended.
    /// </summary>
    public async Task<int> SignOutOtherDevicesAsync(HttpContext http, long userId)
    {
        var current = RefreshHash(http) ?? [];
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        await SecondFactor.TrustedDevices.ForgetOthersAsync(db, http, userId);
        return await db.Sessions.Where(s => s.UserId == userId && s.TokenHash != current).ExecuteDeleteAsync(http.RequestAborted);
    }

    /// <summary>AUTH-36: removes both cookies of this browser, for a session that is already gone.</summary>
    public static void DeleteCookies(HttpContext http)
    {
        http.Response.Cookies.Delete(CookieName, Cookie(lifetime: null));
        http.Response.Cookies.Delete(RefreshCookieName, Cookie(lifetime: null));
    }

    /// <summary>The client address, an IPv4 address mapped into IPv6 as plain IPv4. Never X-Forwarded-For (rule 13).</summary>
    public static System.Net.IPAddress? Address(HttpContext http) =>
        http.Connection.RemoteIpAddress is { IsIPv4MappedToIPv6: true } mapped ? mapped.MapToIPv4() : http.Connection.RemoteIpAddress;

    /// <summary>SITE-39: when this browser's session of the user started (its login), or null when it has none.</summary>
    public async Task<DateTimeOffset?> LoginTimeAsync(HttpContext http, long userId)
    {
        if (RefreshHash(http) is not { } current) return null;
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        return await db.Sessions.Where(s => s.TokenHash == current && s.UserId == userId)
            .Select(s => (DateTimeOffset?)s.CreatedAt).FirstOrDefaultAsync(http.RequestAborted);
    }

    /// <summary>AUTH-31: the session row of this browser's user, or null when it sent no refresh token or the session ended.</summary>
    public async Task<long?> SessionIdAsync(HttpContext http, long userId)
    {
        if (RefreshHash(http) is not { } current) return null;
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        return await db.Sessions.Where(s => s.TokenHash == current && s.UserId == userId)
            .Select(s => (long?)s.Id).FirstOrDefaultAsync(http.RequestAborted);
    }

    /// <summary>AUTH-68: the proofs of this browser's session of the user, oldest first; null when it has no session row.</summary>
    public async Task<List<SessionProof>?> ProofsAsync(HttpContext http, long userId)
    {
        if (await SessionIdAsync(http, userId) is not { } sessionId) return null;
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        return await SessionProofs.OfAsync(db, sessionId, http.RequestAborted);
    }

    /// <summary>
    /// AUTH-60: a step-up proof (an SMS or email code to this account's own contact) goes into this browser's session of the
    /// same user. It never starts a session or changes the user. False when this browser has no session of the user.
    /// </summary>
    public async Task<bool> AddProofAsync(HttpContext http, long userId, string method)
    {
        if (await SessionIdAsync(http, userId) is not { } sessionId) return false;
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        await SessionProofs.AddAsync(db, sessionId, [new SessionProof(method, time.GetUtcNow())], http.RequestAborted);
        return true;
    }

    public static long UserId(ClaimsPrincipal user) =>
        long.Parse(user.FindFirstValue(UserIdClaim)!, CultureInfo.InvariantCulture);

    /// <summary>Tells the standard JWT handler where the token is and how to check it.</summary>
    public void Configure(JwtBearerOptions jwt)
    {
        jwt.MapInboundClaims = false;
        jwt.TokenValidationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = key.Key,
            ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256],
            // One system signs and reads the token, so issuer and audience say nothing.
            ValidateIssuer = false,
            ValidateAudience = false,
            RequireExpirationTime = true,
            // The injected clock decides, so tests can move time.
            LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var now = time.GetUtcNow().UtcDateTime;
                return notBefore <= now && now < expires;
            },
        };
        jwt.Events = new JwtBearerEvents
        {
            // AUTH-22: only the cookie holds a session, never the Authorization header (that is for access keys).
            OnMessageReceived = context =>
            {
                context.Token = context.Request.Cookies[CookieName];
                if (string.IsNullOrEmpty(context.Token)) context.NoResult();
                return Task.CompletedTask;
            },
            // AUTH-20: a suspended user's token stops at once, before it expires.
            OnTokenValidated = context =>
            {
                if (context.Principal is { } principal && suspendedUsers.Contains(UserId(principal))) context.Fail("suspended");
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                context.HandleResponse();
                // AUTH-38: a right key from an address its list does not have.
                if (context.HttpContext.Items.ContainsKey(Keys.AccessKeyHandler.AddressRefused))
                {
                    return AuthJson.Error(StatusCodes.Status403Forbidden, "key_address_refused",
                        "This access key does not work from your address. Its owner can change its address list in the account screen.")
                        .ExecuteAsync(context.HttpContext);
                }

                return AuthJson.Unauthorized().ExecuteAsync(context.HttpContext);
            },
        };
    }

    private TimeSpan RefreshLifetime => TimeSpan.FromDays(options.CurrentValue.RefreshTokenDays);

    private void SetCookies(HttpContext http, long userId, string method, string refreshToken)
    {
        var now = time.GetUtcNow();
        var lifetime = TimeSpan.FromMinutes(options.CurrentValue.AccessTokenMinutes);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim(UserIdClaim, userId.ToString(CultureInfo.InvariantCulture)),
                new Claim(MethodClaim, method),
            ]),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = (now + lifetime).UtcDateTime,
            SigningCredentials = new SigningCredentials(key.Key, SecurityAlgorithms.EcdsaSha256),
        });

        http.Response.Cookies.Append(CookieName, token, Cookie(lifetime));
        http.Response.Cookies.Append(RefreshCookieName, refreshToken, Cookie(RefreshLifetime));
    }

    /// <summary>256 random bits. Long and random, so a fast hash is enough to store it (like a bot token).</summary>
    private static string NewRefreshToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    private static byte[] Hash(string refreshToken) => SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(refreshToken));

    /// <summary>The hash of the refresh token this browser sent, or null when it sent none.</summary>
    private static byte[]? RefreshHash(HttpContext http) =>
        http.Request.Cookies[RefreshCookieName] is { Length: > 0 } token ? Hash(token) : null;

    private static CookieOptions Cookie(TimeSpan? lifetime) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        // A length, not a date: it does not depend on the clock of the user's device.
        MaxAge = lifetime,
    };
}
