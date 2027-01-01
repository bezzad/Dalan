using System.Text.Json;
using System.Text.Json.Serialization;
using Dalan.Relay.Contracts;

namespace Dalan.Relay.Chats;

public enum Direction
{
    FromUser = 0,
    FromBot = 1,
}

/// <summary>Whether a user's message reached the bot.</summary>
public enum DeliveryState
{
    Pending = 0,
    Delivered = 1,
    NotDelivered = 2,

    /// <summary>Q-03: the bot got it from get-updates and has not confirmed it yet. Never becomes "not delivered".</summary>
    Received = 3,
}

public sealed class Message
{
    /// <summary>For a user message this is also the update id the bot sees.</summary>
    public long Id { get; private set; }
    public long BotId { get; set; }
    public long UserId { get; set; }

    /// <summary>Sequence number inside the chat, starting at 1.</summary>
    public long Seq { get; set; }

    /// <summary>REL-16: the chat's change counter at the last change of this message. Sync asks for versions above a number.</summary>
    public long Version { get; set; }
    public Direction Direction { get; set; }
    public required MessageContent Content { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? EditedAt { get; set; }

    /// <summary>REL-25: at most one message of a chat is pinned.</summary>
    public bool Pinned { get; set; }

    /// <summary>REL-24: a deleted message keeps its row with no content, so a syncing client learns to remove it.</summary>
    public bool Deleted { get; set; }

    /// <summary>Set only for user messages; null for bot messages.</summary>
    public DeliveryState? Delivery { get; set; }

    public BotMessage ToBot() => new(
        Seq, UserId, Direction == Direction.FromBot, Content.Text, CreatedAt, EditedAt, Content.File?.ToBot(),
        Content.ReplyKeyboard?.ToRows(), Content.InlineKeyboard?.ToRows(), Content.ReplyKeyboard?.ToOptions(),
        MessageEntity.ToBot(Content.Entities), Content.ReplyTo is { } reply && !reply.IsGone() ? reply.ToBot(UserId) : null,
        Content.IconsByKey());
}

/// <summary>REL-52: a copy of the message replied to, as it was when the reply was sent; without its content once that one is deleted (REL-76).</summary>
public sealed class MessageReply
{
    public long Seq { get; set; }
    public bool FromBot { get; set; }
    public string Text { get; set; } = "";
    public DateTimeOffset Date { get; set; }
    public List<MessageEntity>? Entities { get; set; }
    public MessageFile? File { get; set; }

    public static MessageReply Of(Message target) => new()
    {
        Seq = target.Seq,
        FromBot = target.Direction == Direction.FromBot,
        Text = target.Content.Text,
        Date = target.CreatedAt,
        Entities = target.Content.Entities,
        File = target.Content.File,
    };

    /// <summary>REL-76: what stays of the copy when the target is deleted.</summary>
    public MessageReply WithoutContent() => new() { Seq = Seq, FromBot = FromBot };

    /// <summary>REL-76: the target was deleted. A real message always has a text or a file, so this needs no stored flag.</summary>
    public bool IsGone() => Text.Length == 0 && File is null;

    /// <summary>A new object with new lists, for a new content object (EF Core does not move tracked list items).</summary>
    public MessageReply Copy() => new()
    {
        Seq = Seq,
        FromBot = FromBot,
        Text = Text,
        Date = Date,
        Entities = MessageEntity.Of(MessageEntity.ToBot(Entities)),
        File = File is null ? null : MessageFile.Of(File.ToBot()),
    };

    public BotMessage ToBot(long userId) => new(Seq, userId, FromBot, Text, Date, File: File?.ToBot(), Entities: MessageEntity.ToBot(Entities));
}

/// <summary>REL-53: stored form of <see cref="TextEntity"/>.</summary>
public sealed class MessageEntity
{
    public string Type { get; set; } = "";
    public int Offset { get; set; }
    public int Length { get; set; }
    public string? Url { get; set; }
    public string? Language { get; set; }

    /// <summary>REL-68: the cells of a table entity as JSON text; a string keeps the stored model flat.</summary>
    public string? Table { get; set; }

    /// <summary>Null for none, so the JSON stays as small as before.</summary>
    public static List<MessageEntity>? Of(List<TextEntity>? entities) => entities is { Count: > 0 }
        ? entities.ConvertAll(e => new MessageEntity
        {
            Type = e.Type, Offset = e.Offset, Length = e.Length, Url = e.Url, Language = e.Language, Table = TableText(e.Table),
        })
        : null;

    public static List<TextEntity>? ToBot(List<MessageEntity>? entities) =>
        entities?.ConvertAll(e => new TextEntity(e.Type, e.Offset, e.Length, e.Url, e.Language, TableOf(e.Table)));

    private static readonly JsonSerializerOptions TableOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string? TableText(TextTable? table) => table is null ? null : JsonSerializer.Serialize(table, TableOptions);

    private static TextTable? TableOf(string? text) => text is null ? null : JsonSerializer.Deserialize<TextTable>(text, TableOptions);
}

/// <summary>Stored as jsonb.</summary>
public sealed class MessageContent
{
    /// <summary>The text, or the caption of a file (may then be empty).</summary>
    public required string Text { get; set; }

    /// <summary>REL-17: null = this message does not change the keyboard; no rows = remove it.</summary>
    public ReplyKeyboard? ReplyKeyboard { get; set; }

    /// <summary>REL-20: buttons under this message.</summary>
    public InlineKeyboard? InlineKeyboard { get; set; }

    /// <summary>REL-82: the SVGs of the buttons of both keyboards, each once. Null or empty for none, also in the rows before m406.</summary>
    public List<MessageIcon>? Icons { get; set; }

    /// <summary>A copy of the file's data (REL-27, REL-28). The bytes are on disk under <see cref="MessageFile.Id"/>.</summary>
    public MessageFile? File { get; set; }

    /// <summary>REL-53: how parts of the text or caption are drawn; null for none.</summary>
    public List<MessageEntity>? Entities { get; set; }

    /// <summary>REL-52: the message this one replies to, as it was then.</summary>
    public MessageReply? ReplyTo { get; set; }

    /// <summary>
    /// A change of a stored message needs a new content object, so EF Core writes the whole jsonb document again.
    /// Every part is a copy: EF Core drops a tracked owned object that moves to a new owner.
    /// </summary>
    public MessageContent Copy() => new()
    {
        Text = Text,
        ReplyKeyboard = ReplyKeyboard?.Copy(),
        InlineKeyboard = InlineKeyboard.Of(InlineKeyboard?.ToRows()),
        File = File is null ? null : MessageFile.Of(File.ToBot()),
        Entities = MessageEntity.Of(MessageEntity.ToBot(Entities)),
        ReplyTo = ReplyTo?.Copy(),
        Icons = Icons?.ConvertAll(icon => new MessageIcon { Key = icon.Key, Svg = icon.Svg }),
    };

    /// <summary>Null when there is no icon, so the JSON stays as small as before.</summary>
    public Dictionary<string, string>? IconsByKey() =>
        Icons is { Count: > 0 } icons ? icons.ToDictionary(icon => icon.Key, icon => icon.Svg, StringComparer.Ordinal) : null;
}

/// <summary>
/// Buttons under the user's input. A tap sends the button's text as a message.
/// Old rows hold only the texts; the styles and flags (REL-17) are new and read as "none" and false.
/// </summary>
public sealed class ReplyKeyboard
{
    public List<KeyboardRow> Rows { get; set; } = [];
    public bool Persistent { get; set; }
    public bool Resize { get; set; }
    public bool OneTime { get; set; }

    public static ReplyKeyboard? Of(List<List<string>>? rows, KeyboardOptions? options = null) =>
        rows is null ? null : new ReplyKeyboard
        {
            Rows = rows.ConvertAll((row) => new KeyboardRow { Buttons = row }),
            Persistent = options?.Persistent ?? false,
            Resize = options?.Resize ?? false,
            OneTime = options?.OneTime ?? false,
        }.WithOptions(options);

    public ReplyKeyboard Copy() => Of(ToRows(), ToOptions())!;

    public List<List<string>> ToRows() => Rows.ConvertAll(row => row.Buttons);

    /// <summary>Null when no flag and no style is set, so the JSON stays as small as before.</summary>
    public KeyboardOptions? ToOptions()
    {
        var styles = Rows.Any(row => row.Styles is not null) ? Rows.ConvertAll(row => row.Styles ?? row.Buttons.ConvertAll(_ => (string?)null)) : null;
        var icons = Rows.Any(row => row.Icons is not null) ? Rows.ConvertAll(row => row.Icons ?? row.Buttons.ConvertAll(_ => (string?)null)) : null;
        var only = Rows.Any(row => row.IconOnly is not null) ? Rows.ConvertAll(row => row.IconOnly ?? row.Buttons.ConvertAll(_ => false)) : null;
        return Persistent || Resize || OneTime || styles is not null || icons is not null
            ? new KeyboardOptions(Persistent, Resize, OneTime, styles, icons, only) : null;
    }

    private ReplyKeyboard WithOptions(KeyboardOptions? options)
    {
        if (options is null) return this;
        for (var i = 0; i < Rows.Count; i++)
        {
            if (options.Styles?[i] is { } styles && styles.Exists(s => s is not null)) Rows[i].Styles = [.. styles];
            if (options.Icons?[i] is { } icons && icons.Exists(s => s is not null)) Rows[i].Icons = [.. icons];
            if (options.IconOnly?[i] is { } only && only.Contains(true)) Rows[i].IconOnly = [.. only];
        }
        return this;
    }
}

public sealed class KeyboardRow
{
    public List<string> Buttons { get; set; } = [];

    /// <summary>One style or null per button; null when no button of the row has a style.</summary>
    public List<string?>? Styles { get; set; }
    public List<string?>? Icons { get; set; }
    public List<bool>? IconOnly { get; set; }
}

public sealed class InlineKeyboard
{
    public List<InlineRow> Rows { get; set; } = [];

    public static InlineKeyboard? Of(List<List<InlineButton>>? rows) => rows is null ? null : new InlineKeyboard
    {
        Rows = rows.ConvertAll(row => new InlineRow
        {
            Buttons = row.ConvertAll(b => new InlineKeyboardButton
            {
                Text = b.Text, Data = b.CallbackData, Url = b.Url, Style = b.Style, SwitchQuery = b.SwitchQuery, Icon = b.Icon, IconOnly = b.IconOnly,
            }),
        }),
    };

    public List<List<InlineButton>> ToRows() =>
        Rows.ConvertAll(row => row.Buttons.ConvertAll(b => new InlineButton(b.Text, b.Data, b.Url, b.Style, b.SwitchQuery, b.Icon, b.IconOnly)));
}

public sealed class InlineRow
{
    public List<InlineKeyboardButton> Buttons { get; set; } = [];
}

public sealed class InlineKeyboardButton
{
    public string Text { get; set; } = "";
    public string? Data { get; set; }
    public string? Url { get; set; }
    public string? Style { get; set; }

    /// <summary>REL-20: text a tap puts in the input after "@username ".</summary>
    public string? SwitchQuery { get; set; }
    public string? Icon { get; set; }
    public bool IconOnly { get; set; }
}

public sealed class MessageFile
{
    public required string Id { get; set; }
    public FileKind Kind { get; set; }
    public required string Name { get; set; }
    public required string ContentType { get; set; }
    public long Size { get; set; }

    /// <summary>REL-50: seconds of a voice, audio or video; null when unknown.</summary>
    public int? Duration { get; set; }

    public static MessageFile Of(BotFile file) =>
        new() { Id = file.Id, Kind = file.Kind, Name = file.Name, ContentType = file.ContentType, Size = file.Size, Duration = file.Duration };

    public BotFile ToBot() => new(Id, Kind, Name, ContentType, Size, Duration);
}
