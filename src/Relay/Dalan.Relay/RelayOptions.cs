namespace Dalan.Relay;

/// <summary>
/// Every Relay limit, section "Relay" of the settings. Starting values are in appsettings.json
/// (docs/DESIGN.md section 18); nothing here is a default.
/// </summary>
public sealed class RelayOptions
{
    public int UpdateExpirySeconds { get; set; }

    /// <summary>REL-56: days a send to a moved chat gets chat_moved with the new id; after that, as any unknown chat.</summary>
    public int MovedChatDays { get; set; }
    public int ExpirySweepSeconds { get; set; }
    public bool LatestCommandWins { get; set; }
    public int PollTimeoutDefaultSeconds { get; set; }
    public int PollTimeoutMaxSeconds { get; set; }
    public int MaxUpdatesPerPoll { get; set; }
    public int MaxTextLength { get; set; }
    public int RateLimitWindowSeconds { get; set; }
    public int BotRequestLimit { get; set; }
    public int UserRequestLimit { get; set; }
    public int MaxMessagesPerSync { get; set; }

    /// <summary>REL-86: a page of messages ends before its contents pass this.</summary>
    public int MaxSyncPageKb { get; set; }
    public int MaxKeyboardButtons { get; set; }
    public int MaxButtonTextLength { get; set; }
    public int MaxStreamsPerUser { get; set; }
    public int StreamHeartbeatSeconds { get; set; }
    public int StreamBufferSize { get; set; }
    public int OutboxPollSeconds { get; set; }
    public int OutboxBatchSize { get; set; }
    public int ClientReconnectMinSeconds { get; set; }
    public int ClientReconnectMaxSeconds { get; set; }
    public int MaxCaptionLength { get; set; }
    public int MaxCallbackDataBytes { get; set; }
    public int MaxButtonUrlLength { get; set; }
    public int CallbackAnswerSeconds { get; set; }

    /// <summary>LIVE-11: how long the client shows a bot's chat action ("typing").</summary>
    public int ChatActionSeconds { get; set; }
    public int MaxCallbackAnswerLength { get; set; }
    public int MaxCommands { get; set; }
    public int MaxCommandDescriptionLength { get; set; }

    /// <summary>Folder of the files; a relative path is under the program's folder.</summary>
    public string FileFolder { get; set; } = "";
    public int MaxFileSizeMb { get; set; }
    public int FileRetentionDays { get; set; }
    public int FileSweepMinutes { get; set; }
    public int UserUploadMbPerDay { get; set; }
    public int BotOnlineSeconds { get; set; }
    public int BotSlowSeconds { get; set; }
    public int ClientStatusRefreshSeconds { get; set; }
    public int MaxBotsPerBuilder { get; set; }
    public int MaxBotNameLength { get; set; }
    public int MaxBotDescriptionLength { get; set; }
    public int MaxBotIconKb { get; set; }

    /// <summary>REL-83: one SVG on a button, in UTF-8.</summary>
    public int MaxIconSvgKb { get; set; }

    /// <summary>REL-83: the different SVGs of the buttons of one call together.</summary>
    public int MaxMessageIconsKb { get; set; }
    public string IconConverterSocket { get; set; } = "";
    public int MaxButtonIcons { get; set; }
    public int MaxButtonIconKb { get; set; }
    public int ButtonIconMaxSide { get; set; }
    public int ButtonIconPixels { get; set; }
    public int ButtonIconUploadsPerHour { get; set; }
    public int ButtonIconConversions { get; set; }
    public int ButtonIconConvertSeconds { get; set; }

    /// <summary>REL-70: how long a passkey check opens a locked bot's chat in one browser.</summary>
    public int BotPasskeyHours { get; set; }

    /// <summary>REL-71: the one-time recovery codes given when a bot's passkey is turned on.</summary>
    public int BotRecoveryCodes { get; set; }
    public int ClientPressWaitSeconds { get; set; }
    public bool SpeechEnabled { get; set; }
    public int SpeechPackMb { get; set; }
    public int SpeechLoadSeconds { get; set; }
    public int SpeechWaitSeconds { get; set; }
    /// <summary>CLI-222: how long the browser keeps the loaded speech engine without use.</summary>
    public int SpeechIdleSeconds { get; set; }
    public int SpeechFileMb { get; set; }
    public int SpeechFileSeconds { get; set; }
    public int MaxTextEntities { get; set; }

    /// <summary>REL-68: the rows (header too) and columns of one table entity.</summary>
    public int MaxTableRows { get; set; }
    public int MaxTableColumns { get; set; }

    /// <summary>REL-40: comma separated keys, like "games,tools".</summary>
    public string ShowcaseCategories { get; set; } = "";
    public int ShowcasePageSize { get; set; }
    public int HistoryMessages { get; set; }
    public int HistoryDays { get; set; }
    public int HistorySweepMinutes { get; set; }

    /// <summary>REL-57: the host of the HTML file viewer. Empty: "view." + Sites:Domain; both empty: the viewer is off.</summary>
    public string FileViewHost { get; set; } = "";

    /// <summary>REL-57: minutes a view link works.</summary>
    public int FileViewMinutes { get; set; }

    public IReadOnlyList<string> Categories =>
        ShowcaseCategories.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public TimeSpan UpdateExpiry => TimeSpan.FromSeconds(UpdateExpirySeconds);
}
