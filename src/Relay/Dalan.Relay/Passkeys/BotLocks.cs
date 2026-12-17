using System.Globalization;
using System.Security.Cryptography;
using Dalan.Relay.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Relay.Passkeys;

/// <summary>
/// REL-70: the bots with Login with Passkey on (in memory, like <see cref="Bots.SuspendedBots"/>, so a chat call needs no extra
/// query) and the browser's passkey check: the cookie <see cref="Cookie"/>, sealed by data protection and bound to the user.
/// </summary>
internal sealed class BotLocks(IDbContextFactory<RelayDb> dbFactory, IDataProtectionProvider protection, IOptionsMonitor<RelayOptions> options, TimeProvider time)
{
    public const string Cookie = "__Host-dalan_bot_passkey";

    private readonly IDataProtector _protector = protection.CreateProtector("Relay.BotPasskey");
    private readonly Lock _lock = new();

    /// <summary>Locked bot to its owner.</summary>
    private Dictionary<long, long> _locked = [];

    /// <summary>The bot is locked and this user is its owner (to anyone else a private bot does not exist, REL-64).</summary>
    public bool IsLockedFor(long botId, long userId)
    {
        lock (_lock) return _locked.TryGetValue(botId, out var owner) && owner == userId;
    }

    public void Set(long botId, long ownerUserId, bool on)
    {
        lock (_lock)
        {
            if (on) _locked[botId] = ownerUserId;
            else _locked.Remove(botId);
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Bots.Where(b => b.Passkey && b.DeletedAt == null).Select(b => new { b.Id, b.OwnerUserId }).ToListAsync(cancellationToken);
        lock (_lock) _locked = rows.ToDictionary(b => b.Id, b => b.OwnerUserId);
    }

    /// <summary>The bot is open to this user in this browser: not locked for them, or checked with a passkey in time.</summary>
    public bool IsOpen(HttpContext http, long botId, long userId) =>
        !IsLockedFor(botId, userId) || OpenUntil(http, userId) > time.GetUtcNow();

    /// <summary>Until when this browser's passkey check holds for this user; the start of time with none.</summary>
    public DateTimeOffset OpenUntil(HttpContext http, long userId)
    {
        var text = http.Request.Cookies[Cookie];
        if (string.IsNullOrEmpty(text)) return DateTimeOffset.MinValue;
        try
        {
            var parts = _protector.Unprotect(text).Split(' ');
            return parts.Length == 2 && long.Parse(parts[0], CultureInfo.InvariantCulture) == userId
                ? DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(parts[1], CultureInfo.InvariantCulture))
                : DateTimeOffset.MinValue;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or OverflowException)
        {
            return DateTimeOffset.MinValue;
        }
    }

    /// <summary>REL-70: this browser passed a passkey check now.</summary>
    public void Open(HttpContext http, long userId)
    {
        var lifetime = TimeSpan.FromHours(options.CurrentValue.BotPasskeyHours);
        var until = time.GetUtcNow().Add(lifetime).ToUnixTimeMilliseconds();
        http.Response.Cookies.Append(Cookie, _protector.Protect(string.Create(CultureInfo.InvariantCulture, $"{userId} {until}")), new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            MaxAge = lifetime,
        });
    }
}
