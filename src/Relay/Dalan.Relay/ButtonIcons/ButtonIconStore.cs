using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using Dalan.Admin.Contracts;
using Dalan.Relay.Builder;
using Dalan.Relay.Contracts;
using Dalan.Relay.Data;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Relay.ButtonIcons;

internal sealed record ButtonIcon(string Name, string Key, bool Tint, DateTimeOffset UpdatedAt)
{
    public string Url(long botId) => string.Create(CultureInfo.InvariantCulture, $"/button-icons/{botId}/{Key}.png");
    public object ForBuilder(long botId) => new { Name, Tint, Url = Url(botId), UpdatedAt };
}

internal sealed record IconPatch(string? Name, bool? Tint);

/// <summary>REL-77, REL-78. Lists never load image bytes. All mutations lock the same row as bot deletion.</summary>
internal sealed class ButtonIconStore(IDbContextFactory<RelayDb> factory, BuilderBots bots, IAuditLog audit,
    IOptionsMonitor<RelayOptions> options, TimeProvider time)
{
    private static BuilderAnswer MissingBot() => BuilderAnswer.Error(404, "bot_not_found", "You have no bot with this id.");
    private static BuilderAnswer MissingIcon() => BuilderAnswer.Error(404, "icon_not_found", "No icon has this name.");
    private static BuilderAnswer Taken() => BuilderAnswer.Error(409, "icon_name_taken", "Choose another icon name.");
    private static BuilderAnswer BadName() => BuilderAnswer.Error(400, "bad_icon_name", "Use 1 to 32 lowercase English letters, digits, - or _. Start with a letter or digit.");

    private static Task<List<ButtonIcon>> ReadAsync(RelayDb db, long botId, CancellationToken cancel) =>
        db.Database.SqlQuery<ButtonIcon>($"""
            SELECT name AS "Name", key AS "Key", tint AS "Tint", updated_at AS "UpdatedAt"
            FROM relay.button_icons WHERE bot_id = {botId} ORDER BY name COLLATE "C"
            """).ToListAsync(cancel);

    public async Task<BuilderAnswer> ListAsync(long userId, long botId, bool builder, CancellationToken cancel)
    {
        await using var db = await factory.CreateDbContextAsync(cancel);
        // Keep the list and its version in the same snapshot, including the authorization check.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancel);
        if (builder && !await bots.MayChangeAsync(db, userId, botId, cancel)) return MissingBot();
        var bot = await db.Bots.Where(b => b.Id == botId && b.DeletedAt == null && (builder || !b.Private || b.OwnerUserId == userId))
            .Select(b => new { Version = b.ButtonIconsVersion, b.SuspendedAt }).SingleOrDefaultAsync(cancel);
        if (bot is null) return MissingBot();
        var hide = !builder && bot.SuspendedAt is not null;
        List<ButtonIcon> icons = hide ? [] : await ReadAsync(db, botId, cancel);
        await transaction.CommitAsync(cancel);
        if (!builder) return new(200, new { Version = hide ? 0 : bot.Version, Icons = icons.Select(i => new { i.Name, i.Tint, Url = i.Url(botId) }) });

        var limits = options.CurrentValue;
        return new(200, new { bot.Version, Max = limits.MaxButtonIcons, MaxKb = limits.MaxButtonIconKb, Icons = icons.Select(i => i.ForBuilder(botId)) });
    }

    private BuilderAnswer? Check(List<ButtonIcon> icons, string name, bool replace)
    {
        if (icons.Exists(i => i.Name == name)) return replace ? null : Taken();
        if (replace) return MissingIcon();
        return icons.Count >= options.CurrentValue.MaxButtonIcons
            ? BuilderAnswer.Error(409, "icon_limit", "Remove an icon before adding another.") : null;
    }

    public async Task<BuilderAnswer?> BeforeUploadAsync(long userId, long botId, string name, bool replace, CancellationToken cancel)
    {
        await using var db = await factory.CreateDbContextAsync(cancel);
        if (!await bots.MayChangeAsync(db, userId, botId, cancel)) return MissingBot();
        if (!ButtonIconName.IsName(name)) return BadName();
        return Check(await ReadAsync(db, botId, cancel), name, replace);
    }

    // A picture means PUT, a patch alone means PATCH, neither means DELETE.
    public async Task<BuilderAnswer> ChangeAsync(long userId, long botId, string name, IconPatch? patch,
        byte[]? picture, bool replace, CancellationToken cancel)
    {
        await using var db = await factory.CreateDbContextAsync(cancel);
        await using var transaction = await db.Database.BeginTransactionAsync(cancel);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM relay.bots WHERE id = {botId} FOR UPDATE", cancel);
        if (!await bots.MayChangeAsync(db, userId, botId, cancel)) return MissingBot();
        var next = patch?.Name ?? name;
        if (!ButtonIconName.IsName(name) || !ButtonIconName.IsName(next)) return BadName();
        var icons = await ReadAsync(db, botId, cancel);
        var old = icons.Find(i => i.Name == name);
        var tint = patch?.Tint ?? old?.Tint ?? true;
        var now = time.GetUtcNow();
        // PostgreSQL timestamps are stored to the microsecond.
        now = now.AddTicks(-(now.Ticks % 10));
        string detail;
        object body;
        if (picture is not null)
        {
            if (Check(icons, name, replace) is { } error) return error;
            var key = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16));
            if (replace)
                await db.Database.ExecuteSqlAsync($"""
                    UPDATE relay.button_icons SET key = {key}, image = {picture}, tint = {tint}, updated_at = {now}
                    WHERE bot_id = {botId} AND name = {name}
                    """, cancel);
            else
                await db.Database.ExecuteSqlAsync($"""
                    INSERT INTO relay.button_icons (bot_id, name, key, tint, image, updated_at)
                    VALUES ({botId}, {name}, {key}, {tint}, {picture}, {now})
                    """, cancel);
            detail = replace ? $"replaced {name}" : $"set {name}";
            body = new ButtonIcon(name, key, tint, now).ForBuilder(botId);
        }
        else if (old is null) return MissingIcon();
        else if (patch is not null)
        {
            if (next == name && tint == old.Tint) return new(200, old.ForBuilder(botId));
            if (next != name && icons.Exists(i => i.Name == next)) return Taken();
            await db.Database.ExecuteSqlAsync($"""
                UPDATE relay.button_icons SET name = {next}, tint = {tint}, updated_at = {now}
                WHERE bot_id = {botId} AND name = {name}
                """, cancel);
            detail = next == name ? $"look {name}" : $"renamed {name} to {next}";
            body = new ButtonIcon(next, old.Key, tint, now).ForBuilder(botId);
        }
        else
        {
            await db.Database.ExecuteSqlAsync($"DELETE FROM relay.button_icons WHERE bot_id = {botId} AND name = {name}", cancel);
            detail = $"removed {name}";
            body = new { Deleted = true };
        }

        await db.Bots.Where(b => b.Id == botId).ExecuteUpdateAsync(set =>
            set.SetProperty(b => b.ButtonIconsVersion, b => b.ButtonIconsVersion + 1), cancel);
        await transaction.CommitAsync(cancel);
        await audit.RecordAsync(userId, "bot.button_icon", BuilderEndpoints.BotTarget(botId), detail, CancellationToken.None);
        return new(picture is not null && !replace ? 201 : 200, body);
    }
}
