namespace Dalan.Relay.Contracts;

public sealed record BotInfo(long Id, string Username, string Name);

/// <summary>
/// The answer to "may this call go on?". <see cref="Bot"/> is set when it may.
/// Otherwise <see cref="Suspended"/> is true when an admin suspended the bot (REL-38), <see cref="RetryAfter"/>
/// is set when the bot is over its limit, and all are empty when the token is wrong.
/// </summary>
public sealed record BotAccess(BotInfo? Bot, TimeSpan? RetryAfter, bool Suspended = false);

/// <summary>What a bot learns about a user. No phone number (REL-10).</summary>
public sealed record BotUser(long Id, string Name, string? Username);

public enum FileKind
{
    Photo,
    Document,
    Audio,
    Voice,
    Video,
}

/// <summary>A stored file (REL-27, REL-28). <see cref="ContentType"/> is its MIME type.</summary>
public sealed record BotFile(string Id, FileKind Kind, string Name, string ContentType, long Size, int? Duration = null);

/// <summary>
/// A button under a message (REL-20). Exactly one of <see cref="CallbackData"/>, <see cref="Url"/> and <see cref="SwitchQuery"/> is set.
/// <see cref="SwitchQuery"/> (may be empty) is put in the user's input after "@username ".
/// <see cref="Icon"/> (REL-79) is the text of an SVG or a key of the message's icons; a stored message has only keys.
/// </summary>
public sealed record InlineButton(string Text, string? CallbackData = null, string? Url = null, string? Style = null, string? SwitchQuery = null,
    string? Icon = null, bool IconOnly = false);

/// <summary>
/// REL-53: a part of a text drawn in a special way, as in Telegram. <see cref="Offset"/> and <see cref="Length"/> count UTF-16 code units.
/// <see cref="Url"/> is for text_link, <see cref="Language"/> for pre, <see cref="Table"/> for table (REL-68).
/// </summary>
public sealed record TextEntity(string Type, int Offset, int Length, string? Url = null, string? Language = null, TextTable? Table = null);

/// <summary>
/// REL-68: the cells of a table entity. Row 0 is the header. <see cref="Align"/> has one "left", "center", "right" or
/// null (the start of the cell's own direction) per column, or is null for all of them.
/// </summary>
public sealed record TextTable(List<List<TableCell>> Rows, List<string?>? Align = null);

/// <summary>REL-68: one cell: plain text with its own entities, offsets inside <see cref="Text"/>.</summary>
public sealed record TableCell(string Text, List<TextEntity>? Entities = null);

/// <summary>
/// REL-17: how the user's client shows a reply keyboard. <see cref="Styles"/> is one style (success, danger, primary) or null
/// per button, in the shape of the rows; null when no button has a style.
/// </summary>
public sealed record KeyboardOptions(bool Persistent = false, bool Resize = false, bool OneTime = false, List<List<string?>>? Styles = null,
    List<List<string?>>? Icons = null, List<List<bool>>? IconOnly = null);

/// <summary>
/// A message of a chat, from the user or from the bot. <see cref="Id"/> is the sequence number in the chat.
/// <see cref="ReplyTo"/> (REL-52) is a copy of the message it replies to, as it was then; that copy has no ReplyTo of its own.
/// <see cref="Icons"/> (REL-82) has the SVGs of the buttons of both keyboards by their keys; null for none.
/// </summary>
public sealed record BotMessage(
    long Id,
    long UserId,
    bool FromBot,
    string Text,
    DateTimeOffset Date,
    DateTimeOffset? EditDate = null,
    BotFile? File = null,
    List<List<string>>? ReplyKeyboard = null,
    List<List<InlineButton>>? InlineKeyboard = null,
    KeyboardOptions? ReplyOptions = null,
    List<TextEntity>? Entities = null,
    BotMessage? ReplyTo = null,
    Dictionary<string, string>? Icons = null);

/// <summary>A press on an inline button (REL-21). <see cref="Message"/> is the bot message that has the button.</summary>
public sealed record BotCallback(string Id, BotMessage Message, string Data);

/// <summary>REL-56: the chat with user <see cref="FromUserId"/> is now the chat with user <see cref="ToUserId"/> (an account merge).</summary>
public sealed record BotChatMoved(long FromUserId, long ToUserId, DateTimeOffset Date);

/// <summary>One update for a bot: a user's message, a button press, or a moved chat (REL-56).</summary>
public sealed record BotUpdate(long Id, BotUser From, BotMessage? Message, BotCallback? Callback, BotChatMoved? ChatMoved = null);

/// <summary>
/// A file to send: an upload (<see cref="Content"/>, <see cref="Name"/>, <see cref="ContentType"/>),
/// or a file the bot already has (<see cref="FileId"/>).
/// </summary>
public sealed record NewFile(FileKind Kind, Stream? Content = null, string? Name = null, string? ContentType = null, string? FileId = null, int? Duration = null);

/// <summary>
/// What a bot sends. With a file, <see cref="Text"/> is the caption and may be empty.
/// <see cref="ReplyTo"/> (REL-52): the message it replies to; when that is gone, <see cref="AllowWithoutReply"/> sends it without the reply.
/// <see cref="Icons"/> (REL-82): SVGs by a key, for the buttons of both keyboards.
/// </summary>
public sealed record OutgoingMessage(
    string Text,
    List<List<string>>? ReplyKeyboard = null,
    List<List<InlineButton>>? InlineKeyboard = null,
    NewFile? File = null,
    KeyboardOptions? ReplyOptions = null,
    List<TextEntity>? Entities = null,
    long? ReplyTo = null,
    bool AllowWithoutReply = false,
    Dictionary<string, string>? Icons = null);

/// <summary>Which part of a message an edit changes (REL-23).</summary>
public enum EditPart
{
    /// <summary>The text, or the caption of a file message.</summary>
    Any,

    /// <summary>Only the text: a file message gives <see cref="BotError.NoText"/>.</summary>
    Text,

    /// <summary>Only the caption: a text message gives <see cref="BotError.NoCaption"/>.</summary>
    Caption,
}

/// <summary>
/// REL-23: null <see cref="Text"/> keeps the text and its entities; the inline keyboard is always replaced (null = none),
/// with the SVGs of <see cref="Icons"/> (REL-85).
/// </summary>
public sealed record MessageEdit(
    string? Text, List<TextEntity>? Entities, List<List<InlineButton>>? InlineKeyboard, EditPart Part = EditPart.Any,
    Dictionary<string, string>? Icons = null);

public sealed record BotCommand(string Command, string Description);

public enum BotError
{
    None,
    TextEmpty,
    TextTooLong,
    BadKeyboard,

    /// <summary>REL-79, REL-84: an icon on a button is empty, cannot be stored, is too long for a key, or is missing with icon_only.</summary>
    BadIcon,

    /// <summary>REL-83: one SVG is over <see cref="IBotGateway.MaxIconSvgKb"/>.</summary>
    IconTooBig,

    /// <summary>REL-83: the SVGs of one call are over <see cref="IBotGateway.MaxMessageIconsKb"/> together.</summary>
    IconsTooBig,
    ChatNotActive,
    MessageNotFound,
    NotEditable,
    NoText,
    NoCaption,
    NotModified,
    ReplyNotFound,
    BadEntities,
    FileTooBig,
    FileNotFound,
    CallbackNotFound,
    BadCommands,
    NotAnImage,
    ImageTooBig,

    /// <summary>REL-62: not one of <see cref="ChatActions.All"/>.</summary>
    BadAction,

    /// <summary>REL-56: the user was merged into another account; <see cref="IBotGateway.MovedToAsync"/> gives the new id.</summary>
    ChatMoved,
}

public sealed record BotResult<T>(BotError Error, T? Value);

/// <summary>REL-62: what a bot may say it is doing.</summary>
public static class ChatActions
{
    public static readonly IReadOnlyList<string> All =
        ["typing", "upload_photo", "upload_video", "upload_voice", "upload_document", "record_voice", "record_video"];
}
