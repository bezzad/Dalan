using System.Text.Json;
using System.Text.Json.Serialization;
using Dalan.Relay.ClientApi;
using Dalan.Relay.Contracts;

namespace Dalan.Relay.BotApi;

internal sealed record UpdatesResponse(IEnumerable<UpdateJson> Updates);

/// <summary>REL-07: an update has a message, a button press (REL-21) or a moved chat (REL-56).</summary>
internal sealed record UpdateJson(
    long UpdateId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IncomingMessageJson? Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CallbackJson? Callback,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChatMovedJson? ChatMoved = null)
{
    public static UpdateJson Of(BotUpdate update)
    {
        var from = new SenderJson(update.From.Id, update.From.Name, update.From.Username);
        return new UpdateJson(
            update.Id,
            update.Message is { } message
                ? new IncomingMessageJson(
                    message.Id, from, message.Text, message.Date, message.File is { } file ? FileJson.Of(file) : null,
                    message.ReplyTo is { } reply ? ReplyJson.Of(reply) : null)
                : null,
            update.Callback is { } callback
                ? new CallbackJson(callback.Id, from, SentMessageJson.Of(callback.Message), callback.Data)
                : null,
            update.ChatMoved is { } moved ? new ChatMovedJson(moved.FromUserId, moved.ToUserId, moved.Date) : null);
    }
}

/// <summary>REL-56: write to <see cref="ToUserId"/> from now on.</summary>
internal sealed record ChatMovedJson(long FromUserId, long ToUserId, DateTimeOffset Date);

internal sealed record IncomingMessageJson(
    long Id,
    SenderJson From,
    string Text,
    DateTimeOffset Date,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FileJson? File,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReplyJson? ReplyTo = null);

internal sealed record CallbackJson(string Id, SenderJson From, SentMessageJson Message, string Data);

/// <summary>What a bot learns about a user. No phone number (REL-10).</summary>
internal sealed record SenderJson(long Id, string Name, string? Username);

internal sealed record SendMessageRequest(
    long? UserId,
    string? Text,
    List<List<JsonElement>>? ReplyKeyboard,
    List<List<InlineButtonRequest>>? InlineKeyboard,
    string? FileId,
    string? Kind,
    bool? ReplyKeyboardPersistent = null,
    bool? ReplyKeyboardResize = null,
    bool? ReplyKeyboardOneTime = null,
    int? Duration = null,
    List<EntityJson>? Entities = null,
    long? ReplyTo = null,
    JsonElement Icons = default);

internal sealed record EditMessageRequest(
    string? Text, List<List<InlineButtonRequest>>? InlineKeyboard, List<EntityJson>? Entities = null, JsonElement Icons = default);

/// <summary>An inline button as a bot sends it. The icon fields are read by <see cref="IconFields"/>, so an error names the wrong one (REL-79).</summary>
internal sealed record InlineButtonRequest(
    string Text, string? CallbackData, string? Url, string? Style = null, string? SwitchQuery = null,
    JsonElement Icon = default, JsonElement IconOnly = default);

internal sealed record PinRequest(long? MessageId);

internal sealed record AnswerRequest(string? Text, bool? ShowAlert);

internal sealed record ActionRequest(string? Action);

internal sealed record CommandsRequest(List<CommandJson>? Commands);

/// <summary>A message of a chat as the bot sees it (REL-08).</summary>
internal sealed record SentMessageJson(
    long Id,
    long UserId,
    string Text,
    DateTimeOffset Date,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<List<string>>? ReplyKeyboard,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<List<InlineButtonJson>>? InlineKeyboard,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FileJson? File,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? Edited,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReplyKeyboardOptionsJson? ReplyKeyboardOptions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<EntityJson>? Entities = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReplyJson? ReplyTo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, string>? Icons = null)
{
    public static SentMessageJson Of(BotMessage message) => new(
        message.Id,
        message.UserId,
        message.Text,
        message.Date,
        message.ReplyKeyboard,
        message.InlineKeyboard?.ConvertAll(row => row.ConvertAll(InlineButtonJson.Of)),
        message.File is { } file ? FileJson.Of(file) : null,
        message.EditDate,
        message.ReplyOptions is { } options ? ReplyKeyboardOptionsJson.Of(options) : null,
        EntityJson.Of(message.Entities),
        message.ReplyTo is { } reply ? ReplyJson.Of(reply) : null,
        message.Icons);
}
