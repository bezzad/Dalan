namespace Dalan.Relay.Contracts;

/// <summary>A bot as the admin sees it (ADM-12). <see cref="Users"/>: the people who started its chat.</summary>
public sealed record AdminBot(
    long Id, string Username, string Name, long OwnerUserId, DateTimeOffset CreatedAt, DateTimeOffset? LastSeenAt, bool Suspended,
    int Users);

/// <summary>A showcase entry that waits for review (ADM-13). The icon bytes stay in Relay.</summary>
public sealed record ShowcaseRequest(
    long BotId, string Username, string Name, long OwnerUserId, bool Suspended, string Description, string Category, bool Icon,
    DateTimeOffset UpdatedAt);

/// <summary>
/// A bot on the admin's Showcase page (ADM-39, ADM-40): a listed one, or an own one that can be added (its texts may be empty).
/// ADM-42: what each language shows, null with no showcase picture, and the names of the present pictures.
/// </summary>
public sealed record ShowcaseBot(
    long Id, string Username, string Name, string Description, string Category, int IconVersion, bool Suspended,
    ShownPicture? Fa, ShownPicture? En, IReadOnlyList<string> Pictures);

/// <summary>ADM-39, ADM-40: the listed bots in the public order, the admin's own bots that can be added, and the categories.</summary>
public sealed record ShowcaseBots(IReadOnlyList<ShowcaseBot> Listed, IReadOnlyList<ShowcaseBot> Own, IReadOnlyList<string> Categories);

public enum ShowcaseAdd
{
    Added,

    /// <summary>No description, a too long one, or an unknown category.</summary>
    BadText,

    /// <summary>Not a public, live, unlisted bot of this owner.</summary>
    NotFound,
}

/// <summary>ADM-42: the limits of ADM-38; Admin owns the settings.</summary>
public sealed record ShowcasePictureLimits(int MaxKb, int MaxSide, int AltMaxLength);

public enum ShowcaseSet
{
    Done,

    /// <summary>The bot is not listed.</summary>
    NotFound,
    BadPicture,
    BadText,
}

/// <summary>
/// ADM-26: of the users asked about, who owns a bot (deleted ones too), whose bot ever polled, and whose bot another person chatted with.
/// </summary>
public sealed record BotProgress(IReadOnlySet<long> Made, IReadOnlySet<long> Connected, IReadOnlySet<long> Used);

/// <summary>ADM-19: counts for the admin overview.</summary>
public sealed record BotCounts(int Bots, int Online, int ShowcaseRequests);

/// <summary>What the admin door asks of Relay (ADM-12, ADM-13, REL-38, AUTH-20).</summary>
public interface IBotAdmin
{
    /// <summary>
    /// Exact id, username or owner id; an empty query finds every bot. Newest first; <paramref name="before"/> gives the next page (ADM-12).
    /// </summary>
    Task<IReadOnlyList<AdminBot>> SearchAsync(string query, long? before, int limit, CancellationToken cancellationToken);

    /// <summary>ADM-20: one bot by id (also a deleted one), or null.</summary>
    Task<AdminBot?> FindAsync(long botId, CancellationToken cancellationToken);

    /// <summary>ADM-20: the bots of one owner that are not deleted, newest first.</summary>
    Task<IReadOnlyList<AdminBot>> OwnedByAsync(long ownerUserId, CancellationToken cancellationToken);

    /// <summary>ADM-11: how many bots (not deleted) each of these users owns. A user with none is not in the answer.</summary>
    Task<IReadOnlyDictionary<long, int>> CountByOwnerAsync(IReadOnlyCollection<long> ownerUserIds, CancellationToken cancellationToken);

    /// <summary>REL-38. Null when the bot does not exist.</summary>
    Task<AdminBot?> SetSuspendedAsync(long botId, bool suspended, CancellationToken cancellationToken);

    /// <summary>ADM-13: pending entries, oldest change first.</summary>
    Task<IReadOnlyList<ShowcaseRequest>> ShowcaseRequestsAsync(int limit, CancellationToken cancellationToken);

    /// <summary>ADM-13: lists or refuses. A bot that had no place goes to the end; a refused one loses its place. False when the bot has no entry.</summary>
    Task<bool> ReviewShowcaseAsync(long botId, bool approve, CancellationToken cancellationToken);

    /// <summary>ADM-39: every listed bot, suspended ones too, and what <paramref name="ownerUserId"/> can add (ADM-40).</summary>
    Task<ShowcaseBots> ShowcaseBotsAsync(long ownerUserId, CancellationToken cancellationToken);

    /// <summary>ADM-39: changes places with the listed neighbour of this moment. False when the bot is not listed; at an edge nothing changes.</summary>
    Task<bool> MoveShowcaseAsync(long botId, bool up, CancellationToken cancellationToken);

    /// <summary>ADM-40: lists a bot of <paramref name="ownerUserId"/> at the end, with no review.</summary>
    Task<ShowcaseAdd> AddToShowcaseAsync(long ownerUserId, long botId, string description, string category, CancellationToken cancellationToken);

    /// <summary>ADM-42: the showcase pictures of a listed bot and their texts. No change of the pictures keeps the present ones; the bot's own icon stays.</summary>
    Task<ShowcaseSet> SetShowcasePicturesAsync(
        long botId, PicturesChange? pictures, string altFa, string altEn, ShowcasePictureLimits limits, CancellationToken cancellationToken);

    /// <summary>ADM-19: all bots, those online now (REL-33), and showcase entries that wait for review.</summary>
    Task<BotCounts> CountAsync(CancellationToken cancellationToken);

    /// <summary>ADM-25: bots made since <paramref name="since"/> (deleted ones too), by their date in <paramref name="timeZone"/>. A day with none is left out.</summary>
    Task<IReadOnlyDictionary<DateOnly, int>> CreatedPerDayAsync(DateTimeOffset since, string timeZone, CancellationToken cancellationToken);

    /// <summary>ADM-26: how far these users got with bots.</summary>
    Task<BotProgress> ProgressAsync(IReadOnlyCollection<long> userIds, CancellationToken cancellationToken);

    /// <summary>AUTH-20: closes the live streams of a suspended user.</summary>
    void EndUserStreams(long userId);
}
