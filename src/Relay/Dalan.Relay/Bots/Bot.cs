namespace Dalan.Relay.Bots;

public sealed class Bot
{
    public long Id { get; private set; }
    public required string Username { get; set; }
    public required string Name { get; set; }
    public long OwnerUserId { get; set; }

    /// <summary>SHA-256 of the token secret. The token itself is never stored (REL-03).</summary>
    public required byte[] TokenHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>REL-26: the command menu, stored as jsonb.</summary>
    public List<CommandEntry> Commands { get; set; } = [];

    /// <summary>REL-33: the last get-updates call, saved at most once per Relay:BotOnlineSeconds.</summary>
    public DateTimeOffset? LastSeenAt { get; set; }

    /// <summary>REL-38: set while an admin has suspended the bot.</summary>
    public DateTimeOffset? SuspendedAt { get; set; }

    /// <summary>
    /// REL-49: set when the owner deleted the bot. The row and its chats stay for the admin; the username is free again
    /// (the unique index covers only bots that are not deleted). Chats point to the bot id, never to the username.
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>REL-64: only the builder finds, writes to and sees the QR code of a private bot.</summary>
    public bool Private { get; set; }

    /// <summary>REL-69: Login with Passkey: the owner opens the bot's chat only after a passkey check (REL-70). False for every bot at first.</summary>
    public bool Passkey { get; set; }

    /// <summary>
    /// REL-65: the name of the builder's site this bot is linked to (the PC of the Dalan console). Shown only while that
    /// site is still the builder's, since a deleted name can be taken by someone else.
    /// </summary>
    public string? Site { get; set; }

    /// <summary>REL-51: PNG, JPEG or WebP; null when the bot has no icon.</summary>
    public byte[]? Icon { get; set; }
    public string? IconType { get; set; }

    /// <summary>REL-51: 0 with no icon, higher after every change. Clients use it as the cache key (?v=).</summary>
    public int IconVersion { get; set; }
    public int ButtonIconsVersion { get; set; }

    /// <summary>REL-54: width and height read from the picture's header when it is saved; null with no icon, or when the header cannot be read.</summary>
    public int? IconWidth { get; set; }
    public int? IconHeight { get; set; }
}

public sealed class CommandEntry
{
    public string Command { get; set; } = "";
    public string Description { get; set; } = "";
}
