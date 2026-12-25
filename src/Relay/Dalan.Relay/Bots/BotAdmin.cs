using System.Globalization;
using Dalan.Relay.Contracts;
using Dalan.Relay.Data;
using Dalan.Relay.Live;
using Dalan.Relay.Showcase;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace Dalan.Relay.Bots;

/// <summary>ADM-12, ADM-13, ADM-39, ADM-40, ADM-42 and REL-38: what the admin door asks of Relay.</summary>
internal sealed class BotAdmin(
    IDbContextFactory<RelayDb> dbFactory, SuspendedBots suspendedBots, IMessageNotifier notifier, BotPresence presence, TimeProvider time,
    IOptionsMonitor<RelayOptions> options)
    : IBotAdmin
{
    public async Task<IReadOnlyList<AdminBot>> SearchAsync(
        string query, long? before, int limit, CancellationToken cancellationToken)
    {
        var text = query.Trim().TrimStart('@');
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bots = db.Bots.Where(b => before == null || b.Id < before);
        if (text.Length > 0)
        {
            var id = long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
#pragma warning disable CA1308 // Bot usernames are stored in lower case (REL-36).
            var lower = text.ToLowerInvariant();
#pragma warning restore CA1308
#pragma warning disable CA1304, CA1311, CA1862 // Runs in PostgreSQL as lower(username), which the unique index covers.
            bots = bots.Where(b => b.Id == id || b.OwnerUserId == id || b.Username.ToLower() == lower);
#pragma warning restore CA1304, CA1311, CA1862
        }

        return await Shape(db, bots.OrderByDescending(b => b.Id).Take(limit)).ToListAsync(cancellationToken);
    }

    public async Task<AdminBot?> FindAsync(long botId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Shape(db, db.Bots.Where(b => b.Id == botId)).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminBot>> OwnedByAsync(long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Shape(db, db.Bots.Where(b => b.OwnerUserId == ownerUserId && b.DeletedAt == null).OrderByDescending(b => b.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<long, int>> CountByOwnerAsync(
        IReadOnlyCollection<long> ownerUserIds, CancellationToken cancellationToken)
    {
        if (ownerUserIds.Count == 0) return new Dictionary<long, int>();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Bots.AsNoTracking()
            .Where(b => ownerUserIds.Contains(b.OwnerUserId) && b.DeletedAt == null)
            .GroupBy(b => b.OwnerUserId)
            .Select(g => new { Owner = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Owner, g => g.Count, cancellationToken);
    }

    public async Task<AdminBot?> SetSuspendedAsync(long botId, bool suspended, CancellationToken cancellationToken)
    {
        var at = suspended ? time.GetUtcNow() : (DateTimeOffset?)null;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var changed = await db.Bots.Where(b => b.Id == botId)
            .ExecuteUpdateAsync(set => set.SetProperty(b => b.SuspendedAt, b => suspended ? b.SuspendedAt ?? at : null), cancellationToken);
        if (changed == 0) return null;

        suspendedBots.Set(botId, suspended);
        return await Shape(db, db.Bots.Where(b => b.Id == botId)).FirstAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ShowcaseRequest>> ShowcaseRequestsAsync(int limit, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Showcase.AsNoTracking()
            .Where(e => e.State == ShowcaseState.Pending)
            .OrderBy(e => e.UpdatedAt)
            .Take(limit)
            .Join(db.Bots, e => e.BotId, b => b.Id, (e, b) => new ShowcaseRequest(
                b.Id, b.Username, b.Name, b.OwnerUserId, b.SuspendedAt != null, e.Description, e.Category, b.IconType != null, e.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ReviewShowcaseAsync(long botId, bool approve, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await LockShowcaseAsync(db, cancellationToken);
        var entry = await db.Showcase.FirstOrDefaultAsync(e => e.BotId == botId, cancellationToken);
        if (entry is null) return false;
        await SetStateAsync(db, entry, approve ? ShowcaseState.Listed : ShowcaseState.Refused, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<ShowcaseBots> ShowcaseBotsAsync(long ownerUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var listed = await db.Showcase.AsNoTracking().Where(e => e.State == ShowcaseState.Listed)
            .Join(db.Bots, e => e.BotId, b => b.Id, (e, b) => new { Entry = e, Bot = b })
            .OrderBy(x => x.Entry.Position).ThenBy(x => x.Entry.BotId)
            .Select(x => new
            {
                x.Bot.Id, x.Bot.Username, x.Bot.Name, x.Entry.Description, x.Entry.Category,
                IconVersion = x.Bot.IconType != null ? x.Bot.IconVersion : 0, Suspended = x.Bot.SuspendedAt != null,
                Pictures = db.ShowcasePictures.Where(p => p.BotId == x.Bot.Id)
                    .Select(p => new ShownBotPictures(p.Version, p.BothType != null, p.FaType != null, p.EnType != null, p.AltFa, p.AltEn))
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        var own = await Addable(db, ownerUserId).OrderBy(b => b.Id)
            .Select(b => new ShowcaseBot(b.Id, b.Username, b.Name,
                db.Showcase.Where(e => e.BotId == b.Id).Select(e => e.Description).FirstOrDefault() ?? "",
                db.Showcase.Where(e => e.BotId == b.Id).Select(e => e.Category).FirstOrDefault() ?? "",
                b.IconType != null ? b.IconVersion : 0, false, null, null, Array.Empty<string>()))
            .ToListAsync(cancellationToken);
        return new ShowcaseBots(
            [.. listed.Select(b => new ShowcaseBot(b.Id, b.Username, b.Name, b.Description, b.Category, b.IconVersion, b.Suspended,
                b.Pictures?.For(b.Id, ShowcasePictures.ForFa), b.Pictures?.For(b.Id, ShowcasePictures.ForEn), b.Pictures?.Present ?? []))],
            own, options.CurrentValue.Categories);
    }

    public async Task<ShowcaseSet> SetShowcasePicturesAsync(
        long botId, PicturesChange? pictures, string altFa, string altEn, ShowcasePictureLimits limits, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await LockShowcaseAsync(db, cancellationToken);
        if (!await db.Showcase.AnyAsync(e => e.BotId == botId && e.State == ShowcaseState.Listed, cancellationToken)) return ShowcaseSet.NotFound;

        var row = await db.ShowcasePictures.FirstOrDefaultAsync(p => p.BotId == botId, cancellationToken);
        var present = row is null
            ? ShowcasePictures.None
            : new ShowcasePictures(Picture(row.Both, row.BothType), Picture(row.Fa, row.FaType), Picture(row.En, row.EnType));
        var after = pictures is null ? present : present.After(pictures, limits.MaxKb, limits.MaxSide);
        if (after is null) return ShowcaseSet.BadPicture;
        if (after.IsEmpty) (altFa, altEn) = ("", "");
        else if (!Fits(altFa) || !Fits(altEn)) return ShowcaseSet.BadText;

        if (row is null)
        {
            row = new ShowcaseBotPictures { BotId = botId };
            db.ShowcasePictures.Add(row);
        }

        (row.AltFa, row.AltEn) = (altFa, altEn);
        if (pictures is not null)
        {
            (row.Both, row.BothType) = (after.Both?.Bytes, after.Both?.Type);
            (row.Fa, row.FaType) = (after.Fa?.Bytes, after.Fa?.Type);
            (row.En, row.EnType) = (after.En?.Bytes, after.En?.Type);
            row.Version++;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ShowcaseSet.Done;

        bool Fits(string alt) => alt.Length > 0 && alt.Length <= limits.AltMaxLength;

        static ShowcasePicture? Picture(byte[]? bytes, string? type) => bytes is null || type is null ? null : new ShowcasePicture(bytes, type);
    }

    public async Task<bool> MoveShowcaseAsync(long botId, bool up, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await LockShowcaseAsync(db, cancellationToken);
        // REL-43: PostgreSQL puts a row with no place last. A row that waits for a review keeps its place among the others.
        var entries = await db.Showcase.Where(e => e.State == ShowcaseState.Listed || e.Position != null)
            .OrderBy(e => e.Position).ThenBy(e => e.BotId).ToListAsync(cancellationToken);
        for (var i = 0; i < entries.Count; i++) entries[i].Position = i + 1;
        var listed = entries.Where(e => e.State == ShowcaseState.Listed).ToList();
        var at = listed.FindIndex(e => e.BotId == botId);
        if (at < 0) return false;

        var to = up ? at - 1 : at + 1;
        if (to >= 0 && to < listed.Count) (listed[at].Position, listed[to].Position) = (listed[to].Position, listed[at].Position);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<ShowcaseAdd> AddToShowcaseAsync(
        long ownerUserId, long botId, string description, string category, CancellationToken cancellationToken)
    {
        var limits = options.CurrentValue;
        if (description.Length == 0 || description.Length > limits.MaxBotDescriptionLength || !limits.Categories.Contains(category))
            return ShowcaseAdd.BadText;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await LockShowcaseAsync(db, cancellationToken);
        if (!await Addable(db, ownerUserId).AnyAsync(b => b.Id == botId, cancellationToken)) return ShowcaseAdd.NotFound;

        var entry = await db.Showcase.FirstOrDefaultAsync(e => e.BotId == botId, cancellationToken);
        if (entry is null)
        {
            entry = new ShowcaseEntry { BotId = botId, Description = description, Category = category };
            db.Showcase.Add(entry);
        }

        entry.Description = description;
        entry.Category = category;
        entry.UpdatedAt = time.GetUtcNow();
        entry.Position = null;
        await SetStateAsync(db, entry, ShowcaseState.Listed, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ShowcaseAdd.Added;
    }

    /// <summary>ADM-40: public, live bots of this owner that are not listed.</summary>
    private static IQueryable<Bot> Addable(RelayDb db, long ownerUserId) => db.Bots.AsNoTracking()
        .Where(b => b.OwnerUserId == ownerUserId && !b.Private && b.SuspendedAt == null && b.DeletedAt == null
            && !db.Showcase.Any(e => e.BotId == b.Id && e.State == ShowcaseState.Listed));

    /// <summary>Lists (at the end, or in the place it still has) or refuses (its place is gone).</summary>
    private async Task SetStateAsync(RelayDb db, ShowcaseEntry entry, ShowcaseState state, CancellationToken cancellationToken)
    {
        entry.State = state;
        entry.ReviewedAt = time.GetUtcNow();
        entry.Position = state == ShowcaseState.Listed
            ? entry.Position ?? (await db.Showcase.MaxAsync(e => e.Position, cancellationToken) ?? 0) + 1
            : null;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>One change of the list at a time, so two admins never give two bots one place. Readers do not wait.</summary>
    private static async Task<IDbContextTransaction> LockShowcaseAsync(RelayDb db, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE relay.showcase IN SHARE ROW EXCLUSIVE MODE", cancellationToken);
        return transaction;
    }

    public async Task<BotCounts> CountAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var since = time.GetUtcNow() - presence.OnlineTime;
        var recent = await db.Bots.AsNoTracking().Where(b => b.LastSeenAt >= since)
            .Select(b => new { b.Id, b.LastSeenAt }).ToDictionaryAsync(b => b.Id, b => b.LastSeenAt, cancellationToken);
        return new BotCounts(
            await db.Bots.CountAsync(cancellationToken),
            presence.CountOnline(recent),
            await db.Showcase.CountAsync(e => e.State == ShowcaseState.Pending, cancellationToken));
    }

    public async Task<IReadOnlyDictionary<DateOnly, int>> CreatedPerDayAsync(DateTimeOffset since, string timeZone, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Bots.Where(b => b.CreatedAt >= since)
            .GroupBy(b => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(b.CreatedAt.UtcDateTime, timeZone).Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => DateOnly.FromDateTime(g.Day), g => g.Count, cancellationToken);
    }

    public async Task<BotProgress> ProgressAsync(IReadOnlyCollection<long> userIds, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var owned = db.Bots.AsNoTracking().Where(b => userIds.Contains(b.OwnerUserId));
        var made = await owned.Select(b => b.OwnerUserId).Distinct().ToListAsync(cancellationToken);
        var connected = await owned.Where(b => b.LastSeenAt != null).Select(b => b.OwnerUserId).Distinct().ToListAsync(cancellationToken);
        var used = await owned.Where(b => db.Memberships.Any(m => m.BotId == b.Id && m.UserId != b.OwnerUserId))
            .Select(b => b.OwnerUserId).Distinct().ToListAsync(cancellationToken);
        return new BotProgress(made.ToHashSet(), connected.ToHashSet(), used.ToHashSet());
    }

    public void EndUserStreams(long userId) => notifier.EndStreams(userId);

    /// <summary>ADM-12: "users" counts every chat of the bot, whatever its state: each is a person who started it.</summary>
    private static IQueryable<AdminBot> Shape(RelayDb db, IQueryable<Bot> bots) => bots.AsNoTracking().Select(b => new AdminBot(
        b.Id, b.Username, b.Name, b.OwnerUserId, b.CreatedAt, b.LastSeenAt, b.SuspendedAt != null,
        db.Memberships.Count(m => m.BotId == b.Id)));
}
