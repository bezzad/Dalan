using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Relay.Builder;
using Dalan.Relay.Data;
using Dalan.Sites.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Relay.Passkeys;

internal sealed record PasskeyCheckRequest(string? For);

internal sealed record PasskeyCodeRequest(string? Code);

internal sealed record PasskeySwitchRequest(bool? On, string? Code, string? RecoveryCode);

internal sealed record PasskeyCheckJson(string Url);

internal sealed record UnlockedJson(bool Unlocked);

internal sealed record PasskeySwitchJson(
    object Bot,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string[]? RecoveryCodes);

/// <summary>
/// REL-69 to REL-72: Login with Passkey of a private bot. The check runs on the owner's console site (SITE-64) and comes back with a
/// one-time code that only Sites can make and that works once, for the same owner and bot.
/// </summary>
internal sealed class BotPasskeys(
    IDbContextFactory<RelayDb> dbFactory, BotLocks locks, IBotPasskeyChecks checks, IAuditLog audit, IUserDirectory users,
    IOptionsMonitor<RelayOptions> options)
{
    private const string Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    private sealed record OwnBot(long Id, string Username, long OwnerUserId, bool Private, bool Passkey, string? Site);

    /// <summary>REL-72: starts a check on the owner's console site; the way back is the chat or the bot's page.</summary>
    internal async Task<IResult> CheckAsync(long userId, long botId, string? purpose, CancellationToken cancellationToken)
    {
        if (purpose is not ("chat" or "settings")) return ApiJson.BadRequest("""Send JSON like {"for": "chat"} or {"for": "settings"}.""");
        if (await FindAsync(botId, cancellationToken) is not { } bot || bot.OwnerUserId != userId) return BuilderEndpoints.BotNotFound();
        var back = purpose == "chat" ? $"/@{bot.Username}" : $"/dashboard/bots/{bot.Username}";
        var url = await checks.StartAsync(userId, botId, bot.Site, back, fresh: purpose == "settings", cancellationToken);
        return url is null
            ? ApiJson.Error(StatusCodes.Status409Conflict, "no_passkey_site", "First make a console site with a passkey (dalan console setup).")
            : ApiJson.Ok(new PasskeyCheckJson(url));
    }

    /// <summary>REL-70: the code of a check opens the owner's locked bots in this browser for Relay:BotPasskeyHours.</summary>
    internal async Task<IResult> UnlockAsync(HttpContext http, long userId, long botId, string? code)
    {
        if (await FindAsync(botId, http.RequestAborted) is not { } bot || bot.OwnerUserId != userId) return BuilderEndpoints.BotNotFound();
        if (!await checks.RedeemAsync(userId, botId, code, http.RequestAborted)) return BotPasskeyFilter.PasskeyRequired();
        locks.Open(http, userId);
        await audit.RecordAsync(userId, "bot.passkey.unlock", BuilderEndpoints.BotTarget(botId), null, http.RequestAborted);
        return ApiJson.Ok(new UnlockedJson(true));
    }

    /// <summary>
    /// REL-69, REL-71: on with a check's code (only by the owner, only on a private bot), off with a code or a recovery code; an admin
    /// may turn another user's bot off with none. Returns the error, or null and the new recovery codes when it was turned on.
    /// </summary>
    internal async Task<(IResult? Error, string[]? Codes)> SetAsync(long userId, long botId, PasskeySwitchRequest? request, CancellationToken cancellationToken)
    {
        if (request?.On is not { } on)
            return (ApiJson.BadRequest("""Send JSON like {"on": true, "code": "..."} or {"on": false, "recovery_code": "..."}."""), null);
        var bot = await FindAsync(botId, cancellationToken);
        var owner = bot?.OwnerUserId == userId;
        if (bot is null || (!owner && (on || !(await users.GetAccessAsync(userId, cancellationToken)).ActsAsAdmin)))
            return (BuilderEndpoints.BotNotFound(), null);

        if (on)
        {
            if (!bot.Private)
                return (ApiJson.Error(StatusCodes.Status409Conflict, "bot_not_private", "Only a private bot opens with a passkey. Make it private first."), null);
            if (!await checks.RedeemAsync(userId, botId, request.Code, cancellationToken)) return (BotPasskeyFilter.PasskeyRequired(), null);
            var codes = await TurnOnAsync(bot, cancellationToken);
            await audit.RecordAsync(userId, "bot.passkey", BuilderEndpoints.BotTarget(botId), "on", cancellationToken);
            return (null, codes);
        }

        var how = owner ? await ProveAsync(bot.OwnerUserId, botId, request.Code, request.RecoveryCode, cancellationToken) : "admin";
        if (how is null) return (BotPasskeyFilter.PasskeyRequired(), null);
        await TurnOffAsync(botId, cancellationToken);
        await audit.RecordAsync(userId, "bot.passkey", BuilderEndpoints.BotTarget(botId), $"off ({how})", cancellationToken);
        return (null, null);
    }

    /// <summary>REL-72: may the caller make this bot public? True when its passkey is off, for an admin, or with a code or recovery code.</summary>
    internal async Task<bool> MayMakePublicAsync(long userId, long botId, string? code, string? recoveryCode, CancellationToken cancellationToken)
    {
        if (await FindAsync(botId, cancellationToken) is not { Passkey: true } bot) return true;
        if (bot.OwnerUserId != userId) return (await users.GetAccessAsync(userId, cancellationToken)).ActsAsAdmin;
        return await ProveAsync(bot.OwnerUserId, botId, code, recoveryCode, cancellationToken) is not null;
    }

    /// <summary>REL-72: the bot became public: its passkey is off and its recovery codes are gone. Audited when it was on.</summary>
    internal async Task MadePublicAsync(long userId, long botId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.Bots.AnyAsync(b => b.Id == botId && b.Passkey, cancellationToken)) return;
        await TurnOffAsync(botId, cancellationToken);
        await audit.RecordAsync(userId, "bot.passkey", BuilderEndpoints.BotTarget(botId), "off (public)", cancellationToken);
    }

    /// <summary>"code" or "recovery code" when one of them is right (and then used), else null.</summary>
    private async Task<string?> ProveAsync(long ownerUserId, long botId, string? code, string? recoveryCode, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(code)) return await checks.RedeemAsync(ownerUserId, botId, code, cancellationToken) ? "code" : null;
        if (string.IsNullOrWhiteSpace(recoveryCode) || recoveryCode.Length > 64) return null;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var used = await db.Database.ExecuteSqlAsync(
            $"DELETE FROM relay.bot_recovery_codes WHERE bot_id = {botId} AND code_hash = {RecoveryHash(recoveryCode)}", cancellationToken);
        return used == 1 ? "recovery code" : null;
    }

    private async Task<string[]> TurnOnAsync(OwnBot bot, CancellationToken cancellationToken)
    {
        var codes = new string[options.CurrentValue.BotRecoveryCodes];
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await db.Bots.Where(b => b.Id == bot.Id).ExecuteUpdateAsync(set => set.SetProperty(b => b.Passkey, true), cancellationToken);
            await db.Database.ExecuteSqlAsync($"DELETE FROM relay.bot_recovery_codes WHERE bot_id = {bot.Id}", cancellationToken);
            for (var i = 0; i < codes.Length; i++)
            {
                codes[i] = NewRecoveryCode();
                await db.Database.ExecuteSqlAsync(
                    $"INSERT INTO relay.bot_recovery_codes (bot_id, code_hash) VALUES ({bot.Id}, {RecoveryHash(codes[i])})", cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }

        locks.Set(bot.Id, bot.OwnerUserId, true);
        return codes;
    }

    private async Task TurnOffAsync(long botId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Bots.Where(b => b.Id == botId).ExecuteUpdateAsync(set => set.SetProperty(b => b.Passkey, false), cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM relay.bot_recovery_codes WHERE bot_id = {botId}", cancellationToken);
        locks.Set(botId, 0, false);
    }

    private async Task<OwnBot?> FindAsync(long botId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Bots.AsNoTracking().Where(b => b.Id == botId && b.DeletedAt == null)
            .Select(b => new OwnBot(b.Id, b.Username, b.OwnerUserId, b.Private, b.Passkey, b.Site)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>REL-71: 80 random bits as "ABCD-EFGH-IJKL-MNOP" (as AUTH-37): long and random, so a fast hash is enough to keep it.</summary>
    private static string NewRecoveryCode()
    {
        var bytes = RandomNumberGenerator.GetBytes(10);
        var text = new StringBuilder(16);
        for (var bit = 0; bit < 80; bit += 5)
        {
            var value = 0;
            for (var i = 0; i < 5; i++) value = (value << 1) | ((bytes[(bit + i) / 8] >> (7 - ((bit + i) % 8))) & 1);
            text.Append(Base32[value]);
        }

        var code = text.ToString();
        return string.Create(CultureInfo.InvariantCulture, $"{code[..4]}-{code[4..8]}-{code[8..12]}-{code[12..]}");
    }

    /// <summary>The hash of a recovery code, without regard to case, spaces and dashes.</summary>
    private static byte[] RecoveryHash(string code) => SHA256.HashData(Encoding.UTF8.GetBytes(
        code.Replace("-", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant()));
}
