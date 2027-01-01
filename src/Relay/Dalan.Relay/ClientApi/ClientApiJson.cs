using System.Text.Json.Serialization;

namespace Dalan.Relay.ClientApi;

/// <summary>REL-14: a bot in the user's list, with the unread count (REL-32) and the status (REL-33).</summary>
internal sealed record BotJson(long Id, string Username, string Name, int Unread, bool Online, bool Slow, DateTimeOffset? LastSeen, bool Suspended, int IconVersion);

internal sealed record BotsResponse(IEnumerable<BotJson> Bots);

/// <summary>REL-67: <see cref="ConsoleUrl"/> only for the builder of a bot linked to their own site; else left out.</summary>
internal sealed record FoundBotJson(
    long Id, string Username, string Name, bool Started, bool Suspended, int IconVersion,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? ConsoleUrl = null);

/// <summary>REL-58: the answer to deleting a chat.</summary>
internal sealed record DeletedChatJson(bool Deleted);

internal sealed record UserMessageRequest(string? Text, long? ReplyTo = null);

/// <summary>
/// REL-16: <see cref="Oldest"/> is the lowest id the server still holds; a client drops everything below it (CLI-226).
/// <see cref="More"/> (REL-86) is true when the size of the page cut it, else left out.
/// </summary>
internal sealed record MessagesResponse(
    IEnumerable<ChatMessageJson> Messages, ChatMessageJson? Pinned, long Oldest,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? More = null);

/// <summary>REL-75: the answer to a clear that found nothing to remove.</summary>
internal sealed record ClearedJson(long Id, bool Cleared);

/// <summary>The data of a "message" event in the live stream (LIVE-02).</summary>
internal sealed record MessageEventJson(long BotId, ChatMessageJson Message);

/// <summary>The data of an "answer" event in the live stream (LIVE-09).</summary>
internal sealed record AnswerEventJson(
    long BotId,
    string CallbackId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Text,
    bool ShowAlert);

/// <summary>The data of a "read" event in the live stream (LIVE-10).</summary>
internal sealed record ReadEventJson(long BotId, int Unread);

/// <summary>LIVE-11.</summary>
internal sealed record ActionEventJson(long BotId, string Action, int Seconds);

internal sealed record ReadRequest(long? MessageId);

internal sealed record UnreadJson(int Unread);

internal sealed record StatusJson(bool Online, bool Slow, DateTimeOffset? LastSeen, int ButtonIconsVersion);

internal sealed record PressRequest(long? MessageId, string? Data);

internal sealed record PressJson(string Id);

internal sealed record CommandsJson(IEnumerable<CommandJson> Commands);

internal sealed record CommandJson(string Command, string Description);

/// <summary>REL-18: what the client must know and may not hard-code.</summary>
internal sealed record ClientSettingsJson(
    int MaxTextLength, int MaxCaptionLength, int MaxFileSizeMb, int SyncPageSize, int ReconnectMinSeconds, int ReconnectMaxSeconds,
    int StatusRefreshSeconds, int MaxBotIconKb, int PressWaitSeconds, bool FileView,
    bool SpeechEnabled, int SpeechPackMb, int SpeechLoadSeconds, int SpeechWaitSeconds, int SpeechIdleSeconds,
    int SpeechFileMb, int SpeechFileSeconds);

/// <summary>REL-70: what find answers the owner of a locked bot before a passkey check.</summary>
internal sealed record LockedBotJson(long Id, string Username, string Name, int IconVersion, bool PasskeyRequired);
