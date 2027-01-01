using System.Data;
using Dalan.Relay.BotApi;
using Dalan.Relay.Bots;
using Dalan.Relay.Buttons;
using Dalan.Relay.ButtonIcons;
using Dalan.Relay.Builder;
using Dalan.Relay.Chats;
using Dalan.Relay.Data;
using Dalan.Relay.Files;
using Dalan.Relay.Live;
using Dalan.Relay.Mcp;
using Dalan.Relay.Passkeys;
using Dalan.Relay.Push;
using Dalan.Sites.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Relay.ClientApi;

/// <summary>The door for people: what the PWA calls. It never runs bot logic; the bot at home does.</summary>
internal static class ClientApiEndpoints
{
    public static void MapClientApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api").RequireAuthorization().AddEndpointFilter<ClientApiFilter>();
        api.MapGet("/settings", Settings);
        api.MapGet("/bots", ListBotsAsync);
        api.MapGet("/bots/by-username/{username}", FindBotAsync);
        // REL-70: a bot with Login with Passkey on opens for its owner only after a passkey check in this browser.
        var bot = api.MapGroup("/bots/{botId:long}").AddEndpointFilter<BotPasskeyFilter>();
        bot.MapPost("/messages", SendMessageAsync);
        bot.MapGet("/messages", GetMessagesAsync);
        bot.MapDelete("/messages", ClearMessagesAsync);
        bot.MapDelete("/messages/{messageId:long}", DeleteMessageAsync);
        bot.MapPost("/files", SendFileAsync);
        bot.MapGet("/files/{fileId}", GetFileAsync);
        bot.MapPost("/files/{fileId}/view", FileView.LinkAsync);
        bot.MapPost("/callbacks", PressAsync);
        bot.MapGet("/commands", GetCommandsAsync);
        bot.MapPost("/read", ReadAsync);
        bot.MapGet("/status", StatusAsync);
        bot.MapGet("/button-icons", ButtonIconEndpoints.ChatAsync);
        endpoints.MapGet("/button-icons/{botId:long}/{key}.png", ButtonIconEndpoints.PictureAsync);
        bot.MapGet("/qr", BotQr.GetAsync);
        bot.MapDelete("/chat", DeleteChatAsync);
        api.MapBotPasskeys();
        api.MapGet("/events", EventStream.RunAsync);
        api.MapPush();
        api.MapBuilder();
        api.MapMcpDoor();
    }

    private static IResult Settings(IOptionsMonitor<RelayOptions> options, FileView view)
    {
        var relay = options.CurrentValue;
        return ApiJson.Ok(new ClientSettingsJson(
            relay.MaxTextLength, relay.MaxCaptionLength, relay.MaxFileSizeMb, relay.MaxMessagesPerSync,
            relay.ClientReconnectMinSeconds, relay.ClientReconnectMaxSeconds, relay.ClientStatusRefreshSeconds, relay.MaxBotIconKb,
            relay.ClientPressWaitSeconds, view.Host is not null,
            relay.SpeechEnabled, relay.SpeechPackMb, relay.SpeechLoadSeconds, relay.SpeechWaitSeconds,
            relay.SpeechIdleSeconds,
            relay.SpeechFileMb, relay.SpeechFileSeconds));
    }

    /// <summary>REL-14: the bots this user has an active chat with, newest chat first.</summary>
    private static async Task<IResult> ListBotsAsync(HttpContext http, IDbContextFactory<RelayDb> dbFactory, BotPresence presence)
    {
        var userId = ClientApiFilter.UserId(http);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var bots = await db.Memberships
            .Where(m => m.UserId == userId && m.State == MembershipState.Active)
            .OrderByDescending(m => m.StartedAt)
            // REL-49: a deleted bot leaves the user's list; its chat stays for the admin.
            .Join(db.Bots.Where(b => b.DeletedAt == null), m => m.BotId, b => b.Id, (chat, bot) => new
            {
                bot.Id,
                bot.Username,
                bot.Name,
                IconVersion = bot.IconType != null ? bot.IconVersion : 0,
                bot.LastSeenAt,
                Suspended = bot.SuspendedAt != null,
                // REL-32: the same count as in ChatService.ReadAsync.
                Unread = db.Messages.Count(m => m.BotId == chat.BotId && m.UserId == chat.UserId
                    && m.Direction == Direction.FromBot && !m.Deleted && m.Seq > chat.LastReadSeq),
            })
            .ToListAsync(http.RequestAborted);

        return ApiJson.Ok(new BotsResponse(bots.Select(bot =>
        {
            var status = presence.Of(bot.Id, bot.LastSeenAt);
            return new BotJson(bot.Id, bot.Username, bot.Name, bot.Unread, status.Online, status.Slow, status.LastSeen, bot.Suspended, bot.IconVersion);
        })));
    }

    /// <summary>REL-13: this is how a person reaches a bot from its link (/@name).</summary>
    private static async Task<IResult> FindBotAsync(string username, HttpContext http, IDbContextFactory<RelayDb> dbFactory, ISiteDirectory sites, BotLocks locks)
    {
        var userId = ClientApiFilter.UserId(http);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
#pragma warning disable CA1304, CA1311, CA1862 // This runs in PostgreSQL as lower(username), which the unique index covers.
        var bot = await db.Bots.AsNoTracking()
            // REL-64: a private bot is only its builder's.
            .Where(b => b.Username.ToLower() == username.ToLower() && b.DeletedAt == null && (!b.Private || b.OwnerUserId == userId))
            .Select(b => new { b.Id, b.Username, b.Name, b.SuspendedAt, IconVersion = b.IconType != null ? b.IconVersion : 0, b.Private, b.Site, b.OwnerUserId })
            .FirstOrDefaultAsync(http.RequestAborted);
#pragma warning restore CA1304, CA1311, CA1862
        if (bot is null) return BotNotFound();
        // REL-70: a locked bot shows its owner only its name and icon until a passkey check in this browser.
        if (!locks.IsOpen(http, bot.Id, userId))
            return ApiJson.Ok(new LockedBotJson(bot.Id, bot.Username, bot.Name, bot.IconVersion, true));

        // REL-67: the console of a linked bot (public or private), for its builder only, while the linked site is still theirs.
        string? console = null;
        if (bot is { Site: { } site } && bot.OwnerUserId == userId
            && await sites.FindAsync(site, http.RequestAborted) is { } found && found.OwnerUserId == userId)
            console = found.Url;

        var started = await db.Memberships.AnyAsync(
            m => m.BotId == bot.Id && m.UserId == userId && m.State == MembershipState.Active, http.RequestAborted);
        return ApiJson.Ok(new FoundBotJson(bot.Id, bot.Username, bot.Name, started, bot.SuspendedAt is not null, bot.IconVersion, console));
    }

    /// <summary>
    /// REL-58: the user takes a chat off the list. The chat stops (the bot can no longer write); its messages stay for
    /// the admin until the normal expiry (REL-44). The next message of the user starts it again.
    /// </summary>
    private static async Task<IResult> DeleteChatAsync(long botId, HttpContext http, IDbContextFactory<RelayDb> dbFactory)
    {
        var userId = ClientApiFilter.UserId(http);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var stopped = await db.Memberships
            .Where(m => m.BotId == botId && m.UserId == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.State, MembershipState.Stopped), http.RequestAborted);
        return stopped == 0 ? ChatNotFound() : ApiJson.Ok(new DeletedChatJson(true));
    }

    private static IResult ChatNotFound() =>
        ApiJson.Error(StatusCodes.Status404NotFound, "chat_not_found", "You have no chat with this bot.");

    /// <summary>REL-74: the user deletes one message, their own or the bot's.</summary>
    private static async Task<IResult> DeleteMessageAsync(long botId, long messageId, HttpContext http, ChatService chats) =>
        await chats.DeleteByUserAsync(botId, ClientApiFilter.UserId(http), messageId) switch
        {
            (ChatError.None, { } stub) => ApiJson.Ok(ChatMessageJson.Of(stub)),
            (ChatError.ChatNotActive, _) => ChatNotFound(),
            _ => ApiJson.Error(StatusCodes.Status404NotFound, "message_not_found", "This message is not in your chat any more."),
        };

    /// <summary>REL-75: the user clears the chat up to a message; the chat itself stays.</summary>
    private static async Task<IResult> ClearMessagesAsync(long botId, HttpContext http, ChatService chats)
    {
        if (!ApiJson.TryReadNumber(http.Request.Query, "up_to", out var upTo, out var error)) return ApiJson.BadRequest(error);
        if (upTo is null) return ApiJson.BadRequest("Give 'up_to', the id of the newest message to remove, like ?up_to=41.");

        var (result, last, stub) = await chats.ClearAsync(botId, ClientApiFilter.UserId(http), upTo.Value);
        return result != ChatError.None ? ChatNotFound()
            : stub is not null ? ApiJson.Ok(stub)
            : ApiJson.Ok(new ClearedJson(last, true));
    }

    /// <summary>REL-15: a person writes to a bot. The first message starts the chat.</summary>
    private static async Task<IResult> SendMessageAsync(
        long botId, HttpContext http, ChatService chats, IOptionsMonitor<RelayOptions> options)
    {
        if (await ApiJson.ReadAsync<UserMessageRequest>(http) is not { Text: { } text } request)
            return ApiJson.BadRequest("""Send JSON like {"text": "hello", "reply_to": 2} with Content-Type application/json; "reply_to" is optional.""");

        return Sent(await chats.ReceiveFromUserAsync(
            botId, ClientApiFilter.UserId(http), text, null, http.RequestAborted, request.ReplyTo), options);
    }

    /// <summary>
    /// REL-28: the raw file is the body. The name and caption come in headers, percent-encoded.
    /// SEC-05: the custom header X-File-Name is something a form of another site cannot send.
    /// </summary>
    private static async Task<IResult> SendFileAsync(
        long botId, HttpContext http, ChatService chats, FileStore files, IOptionsMonitor<RelayOptions> options)
    {
        var headers = http.Request.Headers;
        var name = Decode(headers["X-File-Name"]);
        var caption = Decode(headers["X-Caption"]) ?? "";
        if (string.IsNullOrWhiteSpace(name) || http.Request.HasFormContentType)
        {
            return ApiJson.BadRequest(
                "Send the file itself as the body, its type as Content-Type, and its name in the header X-File-Name (percent-encoded).");
        }

        // REL-28: a recorded voice says how long it is, in whole seconds.
        int? voiceSeconds = null;
        if (headers.TryGetValue("X-Voice-Duration", out var given))
        {
            if (!int.TryParse(given.ToString(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var seconds))
                return ApiJson.BadRequest("The header X-Voice-Duration must be a whole number of seconds, 0 or more.");

            voiceSeconds = seconds;
        }

        // REL-52: the message this file replies to.
        long? replyTo = null;
        if (headers.TryGetValue("X-Reply-To", out var target))
        {
            if (!long.TryParse(target.ToString(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var seq))
                return ApiJson.BadRequest("The header X-Reply-To must be the id of a message of this chat.");

            replyTo = seq;
        }

        BotApiEndpoints.AllowFileUpload(http, files);
        var upload = new UserUpload(http.Request.Body, name, http.Request.ContentType, voiceSeconds);
        return Sent(await chats.ReceiveFromUserAsync(botId, ClientApiFilter.UserId(http), caption, upload, http.RequestAborted, replyTo), options);
    }

    /// <summary>REL-29: only a file that a message of this user's chat carries.</summary>
    private static async Task<IResult> GetFileAsync(long botId, string fileId, HttpContext http, UserFiles userFiles, FileStore files) =>
        await userFiles.FindAsync(ClientApiFilter.UserId(http), botId, fileId, http.RequestAborted) is { } file && files.Open(file.Id) is { } content
            ? FileResponse.Of(http, file, content)
            : UserFiles.NotFound();

    /// <summary>REL-21: a press on an inline button.</summary>
    private static async Task<IResult> PressAsync(long botId, HttpContext http, ButtonPresses presses, SuspendedBots suspendedBots)
    {
        if (suspendedBots.Contains(botId)) return ApiJson.BotSuspended();
        if (await ApiJson.ReadAsync<PressRequest>(http) is not { MessageId: { } messageId, Data: { } data })
            return ApiJson.BadRequest("""Send JSON like {"message_id": 2, "data": "yes"} with Content-Type application/json.""");

        return await presses.PressAsync(botId, ClientApiFilter.UserId(http), messageId, data, http.RequestAborted) is { } id
            ? ApiJson.Ok(new PressJson(id))
            : ApiJson.Error(StatusCodes.Status404NotFound, "button_not_found",
                "This message has no such button any more. Load the chat again.");
    }

    /// <summary>REL-32: the user read the chat up to a message.</summary>
    private static async Task<IResult> ReadAsync(long botId, HttpContext http, ChatService chats)
    {
        if (await ApiJson.ReadAsync<ReadRequest>(http) is not { MessageId: { } messageId })
            return ApiJson.BadRequest("""Send JSON like {"message_id": 7} with Content-Type application/json.""");

        return await chats.ReadAsync(botId, ClientApiFilter.UserId(http), messageId, http.RequestAborted) is { } unread
            ? ApiJson.Ok(new UnreadJson(unread))
            : BotNotFound();
    }

    /// <summary>REL-33: is the bot's home computer on?</summary>
    private static async Task<IResult> StatusAsync(long botId, HttpContext http, IDbContextFactory<RelayDb> dbFactory, BotPresence presence)
    {
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var bot = await db.Bots.Where(b => b.Id == botId).Select(b => new { b.LastSeenAt, b.SuspendedAt, b.ButtonIconsVersion, b.Private, b.OwnerUserId }).FirstOrDefaultAsync(http.RequestAborted);
        if (bot is null) return BotNotFound();

        var status = presence.Of(botId, bot.LastSeenAt);
        return ApiJson.Ok(new StatusJson(status.Online, status.Slow, status.LastSeen,
            bot.SuspendedAt is null && (!bot.Private || bot.OwnerUserId == ClientApiFilter.UserId(http)) ? bot.ButtonIconsVersion : 0));
    }

    /// <summary>REL-26: the bot's command menu.</summary>
    private static async Task<IResult> GetCommandsAsync(long botId, HttpContext http, BotRegistry bots) =>
        ApiJson.Ok(new CommandsJson((await bots.GetCommandsAsync(botId, http.RequestAborted))
            .Select(c => new CommandJson(c.Command, c.Description))));

    private static IResult Sent((ChatError Error, Message? Message) result, IOptionsMonitor<RelayOptions> options) => result.Error switch
    {
        ChatError.None => ApiJson.Ok(ChatMessageJson.Of(result.Message!)),
        ChatError.TextEmpty => ApiJson.Error(StatusCodes.Status400BadRequest, "text_empty",
            "'text' is empty. Send at least one character."),
        ChatError.TextTooLong => ApiJson.Error(StatusCodes.Status400BadRequest, "text_too_long",
            $"The text is too long: at most {options.CurrentValue.MaxTextLength} characters, or " +
            $"{options.CurrentValue.MaxCaptionLength} for a file caption. Send it as several messages."),
        ChatError.FileTooBig => ApiJson.Error(StatusCodes.Status413PayloadTooLarge, "file_too_big",
            $"The file is bigger than {options.CurrentValue.MaxFileSizeMb} MB."),
        ChatError.UploadLimit => ApiJson.Error(StatusCodes.Status429TooManyRequests, "upload_limit",
            $"You sent {options.CurrentValue.UserUploadMbPerDay} MB of files in the last 24 hours. Try again later."),
        ChatError.UnknownBot => BotNotFound(),
        ChatError.BotSuspended => ApiJson.BotSuspended(),
        ChatError.ReplyNotFound => ApiJson.Error(StatusCodes.Status404NotFound, "message_not_found",
            "The message you reply to is not in this chat, or it was deleted."),
        _ => ApiJson.Error(StatusCodes.Status401Unauthorized, "unauthorized",
            "This account does not exist any more. Log in again."),
    };

    private static string? Decode(string? value)
    {
        try
        {
            return string.IsNullOrEmpty(value) ? null : Uri.UnescapeDataString(value);
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    /// <summary>REL-16: one page of a chat. "after" (a version) is the sync after a reconnect; "before" (an id) loads older messages.</summary>
    private static async Task<IResult> GetMessagesAsync(
        long botId, HttpContext http, IDbContextFactory<RelayDb> dbFactory, IOptionsMonitor<RelayOptions> options)
    {
        var query = http.Request.Query;
        if (!ApiJson.TryReadNumber(query, "after", out var after, out var error)
            || !ApiJson.TryReadNumber(query, "before", out var before, out error)
            || !ApiJson.TryReadNumber(query, "limit", out var limit, out error))
        {
            return ApiJson.BadRequest(error);
        }

        if (limit < 1) return ApiJson.BadRequest("'limit' must be 1 or more.");

        var max = options.CurrentValue.MaxMessagesPerSync;
        var take = (int)Math.Min(limit ?? max, max);
        var userId = ClientApiFilter.UserId(http);

        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var chat = db.Messages.AsNoTracking().Where(m => m.BotId == botId && m.UserId == userId);
        if (before is not null) chat = chat.Where(m => m.Seq < before);
        var end = before ?? long.MaxValue;

        List<Message> page;
        bool more;
        // REL-86: first the sizes, so the server never holds more than one page. Both reads see the same messages.
        await using (await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, http.RequestAborted))
        {
            var sizes = await (after is not null
                ? db.Database.SqlQuery<int>($"""
                    SELECT octet_length(content::text) AS "Value" FROM relay.messages
                    WHERE bot_id = {botId} AND user_id = {userId} AND version > {after} AND seq < {end} ORDER BY version LIMIT {take}
                    """)
                : db.Database.SqlQuery<int>($"""
                    SELECT octet_length(content::text) AS "Value" FROM relay.messages
                    WHERE bot_id = {botId} AND user_id = {userId} AND seq < {end} ORDER BY seq DESC LIMIT {take}
                    """)).ToListAsync(http.RequestAborted);
            var fitting = CountFitting(sizes, options.CurrentValue.MaxSyncPageKb * 1024L);
            more = fitting < sizes.Count;
            if (after is not null)
            {
                // Sync: the oldest changes after the version the client has, so it can ask again for the rest.
                page = await chat.Where(m => m.Version > after).OrderBy(m => m.Version).Take(fitting).ToListAsync(http.RequestAborted);
            }
            else
            {
                page = await chat.OrderByDescending(m => m.Seq).Take(fitting).ToListAsync(http.RequestAborted);
                page.Reverse();
            }
        }

        // The pinned message may be older than the page, so it comes on its own.
        var pinned = await db.Messages.AsNoTracking()
            .FirstOrDefaultAsync(m => m.BotId == botId && m.UserId == userId && m.Pinned, http.RequestAborted);
        // Read last and in one statement: a clear or a new message meanwhile can only make the client drop what is really gone.
        var oldest = await db.Database.SqlQuery<long>($"""
            SELECT COALESCE(
                (SELECT min(seq) FROM relay.messages WHERE bot_id = {botId} AND user_id = {userId}),
                (SELECT last_seq + 1 FROM relay.memberships WHERE bot_id = {botId} AND user_id = {userId}),
                1) AS "Value"
            """).ToListAsync(http.RequestAborted);
        return new CompressedJson<MessagesResponse>(new MessagesResponse(
            page.Select(ChatMessageJson.Of), pinned is null ? null : ChatMessageJson.Of(pinned), oldest[0], more ? true : null));
    }

    /// <summary>REL-86: how many of these sizes fit together, and at least one: a message over the limit is a page of its own.</summary>
    private static int CountFitting(List<int> sizes, long limit)
    {
        var count = 0;
        var total = 0L;
        while (count < sizes.Count && (count == 0 || total + sizes[count] <= limit)) total += sizes[count++];
        return count;
    }

    internal static IResult BotNotFound() => ApiJson.Error(StatusCodes.Status404NotFound, "bot_not_found",
        "There is no bot with this username or id. Check the link.");
}
