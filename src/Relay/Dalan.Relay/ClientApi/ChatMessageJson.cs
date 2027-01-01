using System.Text.Json.Serialization;
using Dalan.Relay.Chats;
using Dalan.Relay.Contracts;

namespace Dalan.Relay.ClientApi;

/// <summary>A message as a person sees it (REL-16). Its id is the sequence number in the chat.</summary>
public sealed record ChatMessageJson(
    long Id,
    long Version,
    string From,
    string Text,
    DateTimeOffset Date,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<List<string>>? ReplyKeyboard = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<List<InlineButtonJson>>? InlineKeyboard = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FileJson? File = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? Edited = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Pinned = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Deleted = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? NotDelivered = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReplyKeyboardOptionsJson? ReplyKeyboardOptions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<EntityJson>? Entities = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReplyJson? ReplyTo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Received = null,
    // REL-75: this stub and every message before it are gone. Only in the answer to a clear and in its event (LIVE-02).
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Cleared = null,
    // REL-82: the SVGs of the buttons, by the keys on them.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, string>? Icons = null)
{
    public static ChatMessageJson Of(Message message) => new(
        message.Seq,
        message.Version,
        message.Direction == Direction.FromBot ? "bot" : "user",
        message.Content.Text,
        message.CreatedAt,
        message.Content.ReplyKeyboard?.ToRows(),
        message.Content.InlineKeyboard?.ToRows().ConvertAll(row => row.ConvertAll(InlineButtonJson.Of)),
        message.Content.File is { } file ? FileJson.Of(file.ToBot()) : null,
        message.EditedAt,
        message.Pinned ? true : null,
        message.Deleted ? true : null,
        message.Delivery == DeliveryState.NotDelivered && !message.Deleted ? true : null,
        message.Content.ReplyKeyboard?.ToOptions() is { } options ? ReplyKeyboardOptionsJson.Of(options) : null,
        EntityJson.Of(MessageEntity.ToBot(message.Content.Entities)),
        message.Content.ReplyTo is { } reply
            ? ReplyJson.Of(reply.ToBot(message.UserId)) with { Deleted = reply.IsGone() ? true : null }
            : null,
        // REL-63: the bot got it; the client shows two ticks (CLI-152).
        message.Delivery is DeliveryState.Received or DeliveryState.Delivered && !message.Deleted ? true : null,
        Icons: message.Content.IconsByKey());
}

/// <summary>REL-53: one formatted part of a text. <see cref="Table"/> only on a table (REL-68).</summary>
public sealed record EntityJson(
    string Type, int Offset, int Length,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Url = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Language = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TableJson? Table = null)
{
    public static List<EntityJson>? Of(List<TextEntity>? entities) =>
        entities?.ConvertAll(e => new EntityJson(e.Type, e.Offset, e.Length, e.Url, e.Language, TableJson.Of(e.Table)));

    public static List<TextEntity>? ToEntities(List<EntityJson>? entities) =>
        entities?.ConvertAll(e => e is null ? null! : new TextEntity(e.Type, e.Offset, e.Length, e.Url, e.Language, e.Table?.ToTable()));
}

/// <summary>REL-68: the cells of a table entity; row 0 is the header.</summary>
public sealed record TableJson(
    List<List<CellJson>> Rows,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<string?>? Align = null)
{
    public static TableJson? Of(TextTable? table) =>
        table is null ? null : new(table.Rows.ConvertAll(row => row.ConvertAll(c => new CellJson(c.Text, EntityJson.Of(c.Entities)))), table.Align);

    /// <summary>Missing rows or cells stay null, for the check of REL-68 to refuse.</summary>
    public TextTable ToTable() => new(
        Rows?.ConvertAll(row => row?.ConvertAll(c => c is null ? null! : new TableCell(c.Text, EntityJson.ToEntities(c.Entities)))!)!,
        Align);
}

/// <summary>REL-68: one table cell.</summary>
public sealed record CellJson(
    string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<EntityJson>? Entities = null);

/// <summary>REL-52: the copy of the message replied to. <see cref="From"/> is "user" or "bot". <see cref="Deleted"/>: that one is gone (REL-76).</summary>
public sealed record ReplyJson(
    long Id,
    string From,
    string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FileJson? File = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<EntityJson>? Entities = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Deleted = null)
{
    public static ReplyJson Of(BotMessage reply) => new(
        reply.Id, reply.FromBot ? "bot" : "user", reply.Text, reply.File is { } file ? FileJson.Of(file) : null, EntityJson.Of(reply.Entities));
}

/// <summary>REL-17: <see cref="Styles"/> has one style or null per button, in the shape of <c>reply_keyboard</c>, and <see cref="Icons"/> one key (REL-79).</summary>
public sealed record ReplyKeyboardOptionsJson(bool Persistent, bool Resize, bool OneTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<List<string?>>? Styles,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<List<string?>>? Icons,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<List<bool>>? IconOnly)
{
    public static ReplyKeyboardOptionsJson Of(KeyboardOptions options) =>
        new(options.Persistent, options.Resize, options.OneTime, options.Styles ?? (options.Icons is null ? [] : null), options.Icons, options.IconOnly);
}

public sealed record InlineButtonJson(
    string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CallbackData,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Url,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Style = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SwitchQuery = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Icon = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IconOnly = false)
{
    public static InlineButtonJson Of(InlineButton button) => new(button.Text, button.CallbackData, button.Url, button.Style, button.SwitchQuery, button.Icon, button.IconOnly);
}

/// <summary>A file in a message: <see cref="Type"/> is the content type.</summary>
public sealed record FileJson(
    string Id, string Kind, string Name, string Type, long Size,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Duration = null)
{
    public static FileJson Of(BotFile file) =>
        new(file.Id, file.Kind.ToString().ToLowerInvariant(), file.Name, file.ContentType, file.Size, file.Duration);
}
