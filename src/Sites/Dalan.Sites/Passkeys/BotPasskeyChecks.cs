using System.Globalization;
using Dalan.Admin.Contracts;
using Dalan.Sites.Contracts;
using Dalan.Sites.Data;
using Dalan.Sites.Login;
using Dalan.Sites.Names;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Passkeys;

/// <summary>What a check's token leads to.</summary>
internal sealed record BotCheckRow(long BotId, string ReturnPath, bool Fresh);

/// <summary>
/// SITE-64, SITE-65: a bot's passkey check on the owner's console site. The token (start) and the code (the way back) are 256 random
/// bits, kept only as hashes, each used once; the code works only for the same owner and bot, and the way back is always Dalan's
/// own address (Admin:SiteUrl) with a path, so it is never an open redirect.
/// </summary>
internal sealed class BotPasskeyChecks(
    IDbContextFactory<SitesDb> dbFactory, SiteBook book, SiteLogins logins, PasskeyStore store, IAuditLog audit,
    IOptionsMonitor<SitesOptions> options, IConfiguration configuration, TimeProvider time) : IBotPasskeyChecks
{
    public async Task<string?> SiteOfAsync(long ownerUserId, string? linkedSite, CancellationToken cancellationToken)
    {
        if (options.CurrentValue.Domain.Length == 0 || !store.HasAny(ownerUserId)) return null;
        var mine = (await book.ListAsync(ownerUserId, cancellationToken)).Where(s => logins.ModeOf(s.Name) == LoginMode.Passkey).ToList();
        return (mine.Find(s => s.Name == linkedSite) ?? mine.FirstOrDefault())?.Name;
    }

    public async Task<string?> StartAsync(long ownerUserId, long botId, string? linkedSite, string returnPath, bool fresh, CancellationToken cancellationToken)
    {
        if (!IsDalanPath(returnPath) || await SiteOfAsync(ownerUserId, linkedSite, cancellationToken) is not { } site) return null;
        var settings = options.CurrentValue;
        var token = PasskeyStore.NewToken();
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM sites.bot_passkey_checks WHERE created_at < {now.AddDays(-1)}", cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO sites.bot_passkey_checks (token_hash, owner_user_id, bot_id, site_name, return_path, fresh, created_at, expires_at)
            VALUES ({PasskeyStore.Hash(token)}, {ownerUserId}, {botId}, {site}, {returnPath}, {fresh}, {now}, {now.AddMinutes(settings.BotPasskeyCheckMinutes)})
            """, cancellationToken);
        // The token is after "#", so no log keeps it.
        return $"{settings.UrlOf(site)}{PasskeyGate.PagePath}/bot#{token}";
    }

    /// <summary>
    /// SITE-65: the page's answer once the owner's passkey session on <paramref name="site"/> is there. <paramref name="checkedAt"/>:
    /// when that session checked the passkey (Unix ms). Returns Dalan's address with the code, or an error code.
    /// </summary>
    public async Task<(string? Url, string? Error)> ConfirmAsync(
        string site, long ownerUserId, string? token, long checkedAt, string address, CancellationToken cancellationToken)
    {
        if (token is not { Length: > 0 and <= 100 }) return (null, "check_used_or_expired");
        var dalan = (configuration["Admin:SiteUrl"] ?? "").TrimEnd('/');
        if (dalan.Length == 0) return (null, "check_used_or_expired");
        var settings = options.CurrentValue;
        var now = time.GetUtcNow();
        var hash = PasskeyStore.Hash(token);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = (await db.Database.SqlQuery<BotCheckRow>($"""
            SELECT bot_id, return_path, fresh FROM sites.bot_passkey_checks
            WHERE token_hash = {hash} AND owner_user_id = {ownerUserId} AND site_name = {site} AND code_hash IS NULL AND expires_at > {now}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        if (row is null || !IsDalanPath(row.ReturnPath)) return (null, "check_used_or_expired");
        // On and off need a passkey checked just now; a chat takes the session as it is (one check for the console and the bot).
        if (row.Fresh && checkedAt <= now.AddMinutes(-settings.PasskeyFreshMinutes).ToUnixTimeMilliseconds()) return (null, "fresh_passkey_required");

        var code = PasskeyStore.NewToken();
        var set = await db.Database.ExecuteSqlAsync($"""
            UPDATE sites.bot_passkey_checks SET code_hash = {PasskeyStore.Hash(code)}, code_expires_at = {now.AddSeconds(settings.BotPasskeyCodeSeconds)}
            WHERE token_hash = {hash} AND code_hash IS NULL AND expires_at > {now}
            """, cancellationToken);
        if (set != 1) return (null, "check_used_or_expired");
        await audit.RecordAsync(ownerUserId, "bot.passkey.check", string.Create(CultureInfo.InvariantCulture, $"bot {row.BotId}"),
            $"site {site}; address {address}", cancellationToken);
        return ($"{dalan}{row.ReturnPath}#passkey={code}", null);
    }

    public async Task<bool> RedeemAsync(long ownerUserId, long botId, string? code, CancellationToken cancellationToken)
    {
        if (code is not { Length: > 0 and <= 100 }) return false;
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.ExecuteSqlAsync($"""
            UPDATE sites.bot_passkey_checks SET used_at = {now}
            WHERE code_hash = {PasskeyStore.Hash(code)} AND owner_user_id = {ownerUserId} AND bot_id = {botId}
                AND used_at IS NULL AND code_expires_at > {now}
            """, cancellationToken) == 1;
    }

    /// <summary>SITE-65: a path of Dalan: one leading "/", never "//" or "/\" (another host), no "#" and nothing unseen.</summary>
    public static bool IsDalanPath(string? path) =>
        path is { Length: > 1 and <= 200 } && path[0] == '/' && path[1] != '/' && !path.Contains('\\', StringComparison.Ordinal)
        && !path.Contains('#', StringComparison.Ordinal) && !path.Any(c => char.IsControl(c) || char.IsWhiteSpace(c));
}
