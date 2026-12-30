using System.Text.RegularExpressions;
using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Relay.Bots;
using Dalan.Relay.Chats;
using Dalan.Relay.Data;
using Dalan.Relay.Passkeys;
using Dalan.Relay.Showcase;
using Dalan.Sites.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Dalan.Relay.Builder;

internal sealed record CreateBotRequest(string? Username, string? Name);

internal sealed record RenameBotRequest(string? Name);

/// <summary>REL-72: <see cref="Code"/> or <see cref="RecoveryCode"/> makes a bot with its passkey on public.</summary>
internal sealed record VisibilityRequest(bool? Private, string? Code = null, string? RecoveryCode = null);

/// <summary>REL-65: <see cref="HasSite"/> tells {"site": null} (unlink) from a body with no "site" at all.</summary>
internal sealed class SiteLinkRequest
{
    private string? _site;

    public string? Site
    {
        get => _site;
        set
        {
            _site = value;
            HasSite = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasSite { get; private set; }
}

internal sealed record DeletedBotJson(long Id, bool Deleted);

internal sealed record BuilderBotJson(
    long Id, string Username, string Name, DateTimeOffset CreatedAt, bool Online, bool Slow, DateTimeOffset? LastSeen, bool Suspended,
    ShowcaseJson? Showcase, int IconVersion, bool Private, string? Site, bool Passkey, string? PasskeySite);

internal sealed record BuilderBotsResponse(IEnumerable<BuilderBotJson> Bots);

internal sealed record NewTokenJson(long Id, string Username, string Name, string Token);

/// <summary>What a builder call answers: the HTTP status and the JSON body (an <see cref="ErrorJson"/> when refused).</summary>
internal sealed record BuilderAnswer(int Status, object Body)
{
    public static BuilderAnswer Error(int status, string code, string message) => new(status, new ErrorJson(code, message));
}

/// <summary>
/// REL-36, REL-37, REL-39, REL-45: a builder's own bots. The one place of these rules; the REST calls and the
/// MCP tools (REL-46) only turn the answer into HTTP or MCP.
/// </summary>
internal sealed partial class BuilderBots(
    IDbContextFactory<RelayDb> dbFactory,
    BotRegistry bots,
    BotPresence presence,
    BotIcons icons,
    IAuditLog audit,
    IUserDirectory users,
    ISiteDirectory sites,
    SuspendedBots suspendedBots,
    NewBotNotice notice,
    BotPasskeys passkeys,
    IBotPasskeyChecks passkeyChecks,
    TimeProvider time,
    IOptionsMonitor<RelayOptions> options)
{
    public async Task<BuilderAnswer> ListAsync(long userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return new BuilderAnswer(StatusCodes.Status200OK,
            new BuilderBotsResponse(await ReadAsync(db, db.Bots.Where(b => b.OwnerUserId == userId && b.DeletedAt == null), cancellationToken)));
    }

    /// <summary>REL-45: one bot with its status, for its owner or an admin.</summary>
    public async Task<BuilderAnswer> GetAsync(long userId, long botId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await MayChangeAsync(db, userId, botId, cancellationToken)) return BotNotFound();
        var found = await ReadAsync(db, db.Bots.Where(b => b.Id == botId), cancellationToken);
        return new BuilderAnswer(StatusCodes.Status200OK, found[0]);
    }

    public async Task<BuilderAnswer> CreateAsync(long userId, CreateBotRequest? request, CancellationToken cancellationToken)
    {
        var limits = options.CurrentValue;
#pragma warning disable CA1308 // Bot usernames are stored in lower case.
        var username = request?.Username?.Trim().TrimStart('@').ToLowerInvariant() ?? "";
#pragma warning restore CA1308
        var name = request?.Name?.Trim() ?? "";
        if (!UsernameShape().IsMatch(username) || name.Length == 0 || name.Length > limits.MaxBotNameLength)
        {
            return BuilderAnswer.Error(StatusCodes.Status400BadRequest, "bad_request",
                $$"""Send JSON like {"username": "weather_bot", "name": "Weather"}: a username of 5 to 32 characters of a-z, 0-9 and _ that starts with a letter, and a name of 1 to {{limits.MaxBotNameLength}} characters.""");
        }

        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            if (await db.Bots.CountAsync(b => b.OwnerUserId == userId && b.DeletedAt == null, cancellationToken) >= limits.MaxBotsPerBuilder)
            {
                return BuilderAnswer.Error(StatusCodes.Status409Conflict, "bot_limit",
                    $"You already have {limits.MaxBotsPerBuilder} bots, the most one builder may have.");
            }
        }

        try
        {
            var (bot, token) = await bots.CreateAsync(userId, username, name, cancellationToken);
            await audit.RecordAsync(userId, "bot.create", BuilderEndpoints.BotTarget(bot.Id), bot.Username, cancellationToken);
            await notice.TellAdminsAsync(userId, bot.Id, bot.Username, bot.Name, cancellationToken);
            return new BuilderAnswer(StatusCodes.Status201Created, new NewTokenJson(bot.Id, bot.Username, bot.Name, token));
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return BuilderAnswer.Error(StatusCodes.Status409Conflict, "username_taken", "Another bot has this username. Choose another one.");
        }
    }

    public async Task<BuilderAnswer> RotateAsync(long userId, long botId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bot = await db.Bots.AsNoTracking().FirstOrDefaultAsync(b => b.Id == botId, cancellationToken);
        if (!await MayChangeAsync(db, userId, botId, cancellationToken) || await bots.RotateTokenAsync(botId, cancellationToken) is not { } token)
            return BotNotFound();

        await audit.RecordAsync(userId, "bot.token", BuilderEndpoints.BotTarget(botId), null, cancellationToken);
        return new BuilderAnswer(StatusCodes.Status200OK, new NewTokenJson(bot!.Id, bot.Username, bot.Name, token));
    }

    /// <summary>REL-48: a new display name. The username stays.</summary>
    public async Task<BuilderAnswer> RenameAsync(long userId, long botId, RenameBotRequest? request, CancellationToken cancellationToken)
    {
        var name = request?.Name?.Trim() ?? "";
        var max = options.CurrentValue.MaxBotNameLength;
        if (name.Length == 0 || name.Length > max)
        {
            return BuilderAnswer.Error(StatusCodes.Status400BadRequest, "bad_request",
                $$"""Send JSON like {"name": "Weather"}: a name of 1 to {{max}} characters.""");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await MayChangeAsync(db, userId, botId, cancellationToken)) return BotNotFound();
        await db.Bots.Where(b => b.Id == botId).ExecuteUpdateAsync(set => set.SetProperty(b => b.Name, name), cancellationToken);
        await audit.RecordAsync(userId, "bot.rename", BuilderEndpoints.BotTarget(botId), name, cancellationToken);
        var found = await ReadAsync(db, db.Bots.Where(b => b.Id == botId), cancellationToken);
        return new BuilderAnswer(StatusCodes.Status200OK, found[0]);
    }

    /// <summary>
    /// REL-64: public or private. Made private, the other users' chats stop (as REL-58) and the bot leaves the showcase;
    /// the builder's own chat stays.
    /// </summary>
    public async Task<BuilderAnswer> SetVisibilityAsync(long userId, long botId, VisibilityRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Private is not { } isPrivate)
            return BuilderAnswer.Error(StatusCodes.Status400BadRequest, "bad_request", """Send JSON like {"private": true}.""");

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await MayChangeAsync(db, userId, botId, cancellationToken)) return BotNotFound();
        // REL-72: public turns Login with Passkey off, so it needs the same check as turning it off.
        if (!isPrivate && !await passkeys.MayMakePublicAsync(userId, botId, request.Code, request.RecoveryCode, cancellationToken))
            return BuilderAnswer.Error(StatusCodes.Status403Forbidden, "passkey_required", "This bot opens with a passkey. Confirm with your passkey to make it public.");

        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await db.Bots.Where(b => b.Id == botId).ExecuteUpdateAsync(set => set.SetProperty(b => b.Private, isPrivate), cancellationToken);
            if (isPrivate)
            {
                var ownerId = await db.Bots.Where(b => b.Id == botId).Select(b => b.OwnerUserId).FirstAsync(cancellationToken);
                await db.Memberships.Where(m => m.BotId == botId && m.UserId != ownerId)
                    .ExecuteUpdateAsync(set => set.SetProperty(m => m.State, MembershipState.Stopped), cancellationToken);
                await db.Showcase.Where(e => e.BotId == botId).ExecuteDeleteAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }

        await audit.RecordAsync(userId, "bot.visibility", BuilderEndpoints.BotTarget(botId), isPrivate ? "private" : "public", cancellationToken);
        if (!isPrivate) await passkeys.MadePublicAsync(userId, botId, cancellationToken);
        var found = await ReadAsync(db, db.Bots.Where(b => b.Id == botId), cancellationToken);
        return new BuilderAnswer(StatusCodes.Status200OK, found[0]);
    }

    /// <summary>REL-65: link the bot to a site of its builder, or unlink it with null.</summary>
    public async Task<BuilderAnswer> SetSiteAsync(long userId, long botId, SiteLinkRequest? request, CancellationToken cancellationToken)
    {
        if (request is not { HasSite: true })
            return BuilderAnswer.Error(StatusCodes.Status400BadRequest, "bad_request", """Send JSON like {"site": "homepc"}, or {"site": null} to unlink.""");

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await MayChangeAsync(db, userId, botId, cancellationToken)) return BotNotFound();

#pragma warning disable CA1308 // Site names are kept in lower case (SITE-02).
        var name = request.Site?.Trim().ToLowerInvariant();
#pragma warning restore CA1308
        if (name is not null)
        {
            var ownerId = await db.Bots.Where(b => b.Id == botId).Select(b => b.OwnerUserId).FirstAsync(cancellationToken);
            if (name.Length == 0 || await sites.FindAsync(name, cancellationToken) is not { } site || site.OwnerUserId != ownerId)
                return BuilderAnswer.Error(StatusCodes.Status404NotFound, "site_not_found", "The bot's builder has no site with this name.");
        }

        await db.Bots.Where(b => b.Id == botId).ExecuteUpdateAsync(set => set.SetProperty(b => b.Site, name), cancellationToken);
        await audit.RecordAsync(userId, "bot.site", BuilderEndpoints.BotTarget(botId), name ?? "none", cancellationToken);
        var found = await ReadAsync(db, db.Bots.Where(b => b.Id == botId), cancellationToken);
        return new BuilderAnswer(StatusCodes.Status200OK, found[0]);
    }

    /// <summary>
    /// REL-49: the bot stops at once (a new secret token nobody has, and it counts as suspended), leaves every list and
    /// the showcase, and its username is free. Its row and chats stay for the admin until the normal history expiry.
    /// </summary>
    public async Task<BuilderAnswer> DeleteAsync(long userId, long botId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await MayChangeAsync(db, userId, botId, cancellationToken)) return BotNotFound();

        var at = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var hash = BotToken.Hash(BotToken.NewSecret());
        await db.Bots.Where(b => b.Id == botId).ExecuteUpdateAsync(set => set
            .SetProperty(b => b.DeletedAt, at)
            .SetProperty(b => b.SuspendedAt, b => b.SuspendedAt ?? at)
            .SetProperty(b => b.TokenHash, hash), cancellationToken);
        await db.Showcase.Where(e => e.BotId == botId).ExecuteDeleteAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM relay.button_icons WHERE bot_id = {botId}", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        suspendedBots.Set(botId, true);
        await audit.RecordAsync(userId, "bot.delete", BuilderEndpoints.BotTarget(botId), null, cancellationToken);
        return new BuilderAnswer(StatusCodes.Status200OK, new DeletedBotJson(botId, true));
    }

    /// <summary>REL-51: sets the icon from <paramref name="content"/>: PNG, JPEG or WebP, at most Relay:MaxBotIconKb.</summary>
    public async Task<BuilderAnswer> SetIconAsync(long userId, long botId, Stream content, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await MayChangeAsync(db, userId, botId, cancellationToken)) return BotNotFound();

        var (read, image) = await icons.ReadAsync(content, cancellationToken);
        if (read == IconResult.Ok && await icons.SetAsync(botId, image, cancellationToken) is var set and not IconResult.Ok) read = set;
        if (read != IconResult.Ok)
        {
            return BuilderAnswer.Error(StatusCodes.Status400BadRequest, "bad_icon",
                $"Send the icon as the body: a PNG, JPEG or WebP image of at most {options.CurrentValue.MaxBotIconKb} KB.");
        }

        await audit.RecordAsync(userId, "bot.icon", BuilderEndpoints.BotTarget(botId), "set", cancellationToken);
        var found = await ReadAsync(db, db.Bots.Where(b => b.Id == botId), cancellationToken);
        return new BuilderAnswer(StatusCodes.Status200OK, found[0]);
    }

    /// <summary>REL-51.</summary>
    public async Task<BuilderAnswer> RemoveIconAsync(long userId, long botId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await MayChangeAsync(db, userId, botId, cancellationToken)) return BotNotFound();

        await icons.RemoveAsync(botId, cancellationToken);
        await audit.RecordAsync(userId, "bot.icon", BuilderEndpoints.BotTarget(botId), "removed", cancellationToken);
        var found = await ReadAsync(db, db.Bots.Where(b => b.Id == botId), cancellationToken);
        return new BuilderAnswer(StatusCodes.Status200OK, found[0]);
    }

    /// <summary>REL-37 and REL-40: only the owner of the bot, or an admin. A deleted bot (REL-49) is nobody's.</summary>
    public async Task<bool> MayChangeAsync(RelayDb db, long userId, long botId, CancellationToken cancellationToken)
    {
        var ownerId = await db.Bots.Where(b => b.Id == botId && b.DeletedAt == null).Select(b => (long?)b.OwnerUserId).FirstOrDefaultAsync(cancellationToken);
        // SEC-15: an admin changes other users' bots only with the second factor on.
        return ownerId is not null && (ownerId == userId || (await users.GetAccessAsync(userId, cancellationToken)).ActsAsAdmin);
    }

    private async Task<List<BuilderBotJson>> ReadAsync(RelayDb db, IQueryable<Bot> query, CancellationToken cancellationToken)
    {
        var found = await query.AsNoTracking()
            .OrderBy(b => b.Id)
            .Select(b => new
            {
                b.Id, b.Username, b.Name, b.CreatedAt, b.LastSeenAt, Suspended = b.SuspendedAt != null, b.Private, b.Site, b.OwnerUserId, b.Passkey,
                IconVersion = b.IconType != null ? b.IconVersion : 0,
            })
            .ToListAsync(cancellationToken);
        var ids = found.ConvertAll(b => b.Id);
        // REL-40: the entry; "icon" says whether the bot has an icon (REL-51).
        var entries = await db.Showcase.AsNoTracking().Where(e => ids.Contains(e.BotId))
            .Select(e => new { e.BotId, e.State, e.Description, e.Category })
            .ToDictionaryAsync(e => e.BotId, e => ShowcaseJson.Of(e.State, e.Description, e.Category, icon: found.Find(b => b.Id == e.BotId)!.IconVersion > 0), cancellationToken);
        // REL-65: a link counts only while its site is still the bot builder's.
        var ownSites = new Dictionary<string, bool>();
        foreach (var bot in found.Where(b => b.Site is not null))
        {
            var key = $"{bot.OwnerUserId}/{bot.Site}";
            if (!ownSites.ContainsKey(key))
                ownSites[key] = await sites.FindAsync(bot.Site!, cancellationToken) is { } site && site.OwnerUserId == bot.OwnerUserId;
        }

        // REL-72: where a private bot's passkey check runs (SITE-64), asked once per owner and linked site.
        var checkSites = new Dictionary<string, string?>();
        foreach (var bot in found.Where(b => b.Private))
        {
            var key = $"{bot.OwnerUserId}/{bot.Site}";
            if (!checkSites.ContainsKey(key)) checkSites[key] = await passkeyChecks.SiteOfAsync(bot.OwnerUserId, bot.Site, cancellationToken);
        }

        return found.ConvertAll(b =>
        {
            var status = presence.Of(b.Id, b.LastSeenAt);
            var site = b.Site is not null && ownSites[$"{b.OwnerUserId}/{b.Site}"] ? b.Site : null;
            return new BuilderBotJson(b.Id, b.Username, b.Name, b.CreatedAt, status.Online, status.Slow, status.LastSeen, b.Suspended,
                entries.GetValueOrDefault(b.Id), b.IconVersion, b.Private, site, b.Passkey,
                b.Private ? checkSites[$"{b.OwnerUserId}/{b.Site}"] : null);
        });
    }

    private static BuilderAnswer BotNotFound() =>
        BuilderAnswer.Error(StatusCodes.Status404NotFound, "bot_not_found", "You have no bot with this id.");

    [GeneratedRegex("^[a-z][a-z0-9_]{4,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex UsernameShape();
}
