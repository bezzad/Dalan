using System.Text;
using System.Text.Json;
using Dalan.Identity.Contracts;
using Dalan.Relay.Bots;
using Dalan.Relay.ClientApi;
using Dalan.Relay.Contracts;
using Dalan.Relay.Data;
using Dalan.Relay.Files;
using Dalan.Relay.Live;
using Dalan.Relay.Outbox;
using Dalan.Relay.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Dalan.Relay.Chats;

public enum ChatError
{
    None,
    UnknownUser,
    UnknownBot,
    TextEmpty,
    TextTooLong,
    ChatNotActive,
    BadKeyboard,
    BadIcon,
    IconTooBig,
    IconsTooBig,
    MessageNotFound,
    NotEditable,
    NoText,
    NoCaption,
    NotModified,
    FileTooBig,
    FileNotFound,
    UploadLimit,
    BotSuspended,
    ReplyNotFound,
    BadEntities,
}

/// <summary>A file a user sends from the client (REL-28).</summary>
/// <summary><paramref name="VoiceSeconds"/> is set by the client for a recorded voice (REL-28).</summary>
public sealed record UserUpload(Stream Content, string Name, string? ContentType, int? VoiceSeconds = null);

/// <summary>Saves and changes the messages of a chat. Both doors of Relay (users and bots) end here.</summary>
public sealed class ChatService(
    IDbContextFactory<RelayDb> dbFactory,
    IUserDirectory users,
    IUpdateQueue queue,
    OutboxWorker outbox,
    DeliveryMarks marks,
    IMessageNotifier notifier,
    FileStore files,
    SuspendedBots suspendedBots,
    IOptionsMonitor<RelayOptions> options,
    TimeProvider time)
{
    /// <summary>
    /// A user writes to a bot, with an optional file. The first message starts the chat (REL-05).
    /// <paramref name="replyTo"/> (REL-52) is a message of this chat that it replies to.
    /// </summary>
    public async Task<(ChatError Error, Message? Message)> ReceiveFromUserAsync(
        long botId, long userId, string text, UserUpload? upload, CancellationToken cancellationToken, long? replyTo = null)
    {
        if (suspendedBots.Contains(botId)) return (ChatError.BotSuspended, null);
        if (CheckText(text, upload is not null) is var error and not ChatError.None) return (error, null);

        var sender = await users.FindAsync(userId, cancellationToken);
        if (sender is null) return (ChatError.UnknownUser, null);
        if (await IsPrivateToOthersAsync(botId, userId, cancellationToken)) return (ChatError.UnknownBot, null);

        var now = time.GetUtcNow();
        StoredFile? file = null;
        if (upload is not null)
        {
            (error, file) = await SaveUserFileAsync(botId, userId, upload, now, cancellationToken);
            if (error != ChatError.None) return (error, null);
        }

        Message? message;
        try
        {
            (error, message) = await SaveAsync(
                db => db.Database.SqlQuery<long>($"""
                    INSERT INTO relay.memberships (bot_id, user_id, state, started_at, last_seq, last_version, last_read_seq)
                    VALUES ({botId}, {userId}, {(int)MembershipState.Active}, {now}, 1, 0, 1)
                    ON CONFLICT (bot_id, user_id) DO UPDATE
                    SET last_seq = relay.memberships.last_seq + 1, last_read_seq = relay.memberships.last_seq + 1,
                        -- REL-58: a deleted chat starts again, at the top of the list.
                        started_at = CASE WHEN relay.memberships.state = {(int)MembershipState.Active} THEN relay.memberships.started_at ELSE {now} END,
                        state = {(int)MembershipState.Active}
                    RETURNING last_seq AS "Value"
                    """),
                new Message
                {
                    BotId = botId,
                    UserId = userId,
                    Direction = Direction.FromUser,
                    Content = new MessageContent { Text = text, File = file is null ? null : MessageFile.Of(file.ToBot()) },
                    CreatedAt = now,
                    Delivery = DeliveryState.Pending,
                },
                file,
                replyTo,
                cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            // The membership points to a bot that does not exist.
            if (file is not null) files.Delete(file.Id);
            return (ChatError.UnknownBot, null);
        }

        if (message is null)
        {
            if (file is not null) files.Delete(file.Id);
            return (error, null);
        }

        // Q-01: the message is saved; only now may the bot see it.
        var replaced = queue.Enqueue(botId, QueuedUpdate.Of(message, sender));
        await marks.MarkNotDeliveredAsync(replaced);
        await RecheckQueuedAsync(message);
        return (ChatError.None, message);
    }

    /// <summary>A bot writes to a user who has started it (REL-08, REL-17, REL-20, REL-27, REL-52, REL-53).</summary>
    public async Task<(ChatError Error, Message? Message)> SendFromBotAsync(
        long botId, long userId, OutgoingMessage outgoing, CancellationToken cancellationToken)
    {
        if (CheckText(outgoing.Text, outgoing.File is not null) is var error and not ChatError.None) return (error, null);
        if (!IsValid(outgoing.ReplyKeyboard, outgoing.ReplyOptions) || !IsValid(outgoing.InlineKeyboard)) return (ChatError.BadKeyboard, null);
        var icons = MessageIcons.Trimmed(outgoing.Icons);
        error = MessageIcons.Check(outgoing.ReplyOptions, outgoing.InlineKeyboard, icons, options.CurrentValue);
        if (error != ChatError.None) return (error, null);
        if (!TextEntities.TryCheck(outgoing.Entities, outgoing.Text, options.CurrentValue, out var entities)) return (ChatError.BadEntities, null);

        var now = time.GetUtcNow();
        StoredFile? newFile = null;
        BotFile? file = null;
        if (outgoing.File is { Content: { } bytes } upload)
        {
            var name = string.IsNullOrWhiteSpace(upload.Name) ? "file" : upload.Name;
            if (await files.SaveAsync(bytes, cancellationToken) is not var (id, size)) return (ChatError.FileTooBig, null);

            newFile = NewFile(id, botId, userId, fromBot: true, upload.Kind, name, FileStore.TypeOf(upload.ContentType, name), size, now, upload.Duration);
            file = newFile.ToBot();
        }
        else if (outgoing.File is { FileId: { } fileId } again)
        {
            // A bot may send again any file of its own, in any of its chats; the kind is the one it asks for now.
            file = await FindFileAsync(botId, fileId, cancellationToken) is { } known
                ? known with { Kind = again.Kind, Duration = again.Duration ?? known.Duration }
                : null;
            if (file is null) return (ChatError.FileNotFound, null);
        }

        var content = new MessageContent
        {
            Text = outgoing.Text,
            ReplyKeyboard = ReplyKeyboard.Of(outgoing.ReplyKeyboard, outgoing.ReplyOptions),
            InlineKeyboard = InlineKeyboard.Of(outgoing.InlineKeyboard),
            File = file is null ? null : MessageFile.Of(file),
            Entities = entities,
        };
        MessageIcons.Keep(content, icons, icons);
        (error, var message) = await SaveAsync(
            db => db.Database.SqlQuery<long>($"""
                UPDATE relay.memberships SET last_seq = last_seq + 1
                WHERE bot_id = {botId} AND user_id = {userId} AND state = {(int)MembershipState.Active}
                RETURNING last_seq AS "Value"
                """),
            new Message
            {
                BotId = botId,
                UserId = userId,
                Direction = Direction.FromBot,
                Content = content,
                CreatedAt = now,
            },
            newFile,
            outgoing.ReplyTo,
            cancellationToken,
            outgoing.AllowWithoutReply);

        if (message is null && newFile is not null) files.Delete(newFile.Id);
        return (error, message);
    }

    /// <summary>REL-23: null text keeps the text and its entities; the inline keyboard and its SVGs (REL-85) are always replaced.</summary>
    public async Task<(ChatError Error, Message? Message)> EditAsync(
        long botId, long userId, long seq, MessageEdit edit, CancellationToken cancellationToken)
    {
        var text = edit.Text;
        if (!IsValid(edit.InlineKeyboard)) return (ChatError.BadKeyboard, null);
        var icons = MessageIcons.Trimmed(edit.Icons);
        var iconError = MessageIcons.Check(null, edit.InlineKeyboard, icons, options.CurrentValue);
        if (iconError != ChatError.None) return (iconError, null);
        List<MessageEntity>? entities = null;
        if (text is not null && !TextEntities.TryCheck(edit.Entities, text, options.CurrentValue, out entities)) return (ChatError.BadEntities, null);

        Message? edited = null;
        var result = await ChangeAsync(botId, userId, async db =>
        {
            edited = await FindAsync(db, botId, userId, seq, cancellationToken);
            if (edited is null) return (ChatError.MessageNotFound, []);
            if (edited.Direction != Direction.FromBot) return (ChatError.NotEditable, []);

            var hasFile = edited.Content.File is not null;
            if (text is not null)
            {
                if (edit.Part == EditPart.Text && hasFile) return (ChatError.NoText, []);
                if (edit.Part == EditPart.Caption && !hasFile) return (ChatError.NoCaption, []);
                if (CheckText(text, hasFile) is var error and not ChatError.None) return (error, []);
            }

            var keyboard = InlineKeyboard.Of(edit.InlineKeyboard is { Count: > 0 } ? edit.InlineKeyboard : null);
            var newText = text ?? edited.Content.Text;
            // Kept lists are copied: EF Core does not let a tracked list item move to the new content object.
            var newEntities = text is null ? MessageEntity.Of(MessageEntity.ToBot(edited.Content.Entities)) : entities;
            var oldIcons = edited.Content.IconsByKey();
            // REL-85: what the buttons show counts, not the keys.
            if (newText == edited.Content.Text && Same(newEntities, edited.Content.Entities)
                && Same(MessageIcons.Drawn(keyboard, icons), MessageIcons.Drawn(edited.Content.InlineKeyboard, oldIcons)))
                return (ChatError.NotModified, []);

            var content = edited.Content.Copy();
            content.Text = newText;
            content.InlineKeyboard = keyboard;
            content.Entities = newEntities;
            MessageIcons.Keep(content, oldIcons, icons);
            edited.Content = content;
            edited.EditedAt = time.GetUtcNow();
            return (ChatError.None, [edited]);
        }, cancellationToken);

        return result == ChatError.None ? (ChatError.None, edited) : (result, null);
    }

    /// <summary>REL-24: the row stays as an empty stub with a new version.</summary>
    public async Task<ChatError> DeleteAsync(long botId, long userId, long seq, CancellationToken cancellationToken)
    {
        var result = await ChangeAsync(botId, userId, async db =>
        {
            var message = await FindAsync(db, botId, userId, seq, cancellationToken);
            if (message is null) return (ChatError.MessageNotFound, []);

            MakeStub(message, keyboardOf: null);
            return (ChatError.None, [message, .. await BlankQuotesAsync(db, botId, userId, seq, seq, cancellationToken)]);
        }, cancellationToken);
        if (result == ChatError.None) queue.Unquote(botId, userId, seq, seq);
        return result;
    }

    /// <summary>
    /// REL-74: the user deletes one message of their chat, from either side, also in a stopped chat or with a suspended bot.
    /// Returns the stub, also when it was deleted before. It takes no cancellation: a delete that began ends, so the rows and the queue agree.
    /// </summary>
    public async Task<(ChatError Error, Message? Stub)> DeleteByUserAsync(long botId, long userId, long seq)
    {
        Message? stub = null;
        var result = await ChangeAsync(botId, userId, async db =>
        {
            stub = await Between(db, botId, userId, seq, seq).FirstOrDefaultAsync();
            if (stub is null) return (ChatError.MessageNotFound, []);
            if (stub.Deleted) return (ChatError.None, []);

            await ExpireFilesAsync(db, botId, userId, seq, seq, [stub.Content.File?.Id]);
            MakeStub(stub, stub.Content);
            return (ChatError.None, [stub, .. await BlankQuotesAsync(db, botId, userId, seq, seq, CancellationToken.None)]);
        }, CancellationToken.None, activeOnly: false);
        if (result != ChatError.None) return (result, null);

        queue.Forget(botId, userId, seq, seq);
        return (ChatError.None, stub);
    }

    /// <summary>
    /// REL-75: the user removes every message up to <paramref name="upTo"/>. The highest one stays as the only stub, with the newest reply
    /// keyboard, so a syncing client learns of it in one event. Null stub: there was nothing to remove. <c>UpTo</c> never passes the last id.
    /// </summary>
    public async Task<(ChatError Error, long UpTo, ChatMessageJson? Stub)> ClearAsync(long botId, long userId, long upTo)
    {
        Message? stub = null;
        ChatMessageJson ToJson(Message message) =>
            message == stub ? ChatMessageJson.Of(message) with { Cleared = true } : ChatMessageJson.Of(message);

        var result = await ChangeAsync(botId, userId, async db =>
        {
            upTo = Math.Min(upTo, await db.Memberships.Where(m => m.BotId == botId && m.UserId == userId).Select(m => m.LastSeq).SingleAsync());
            var quotes = await BlankQuotesAsync(db, botId, userId, 0, upTo, CancellationToken.None);
            // Only what is needed: a chat may hold very many messages.
            var removed = Between(db, botId, userId, 0, upTo).AsNoTracking();
            if (!await removed.AnyAsync(m => !m.Deleted)) return (ChatError.None, quotes);

            var fileIds = await removed.Where(m => m.Content.File != null).Select(m => m.Content.File!.Id).ToListAsync();
            await ExpireFilesAsync(db, botId, userId, 0, upTo, fileIds);
            var withKeyboard = await removed.Where(m => m.Content.ReplyKeyboard != null).OrderByDescending(m => m.Seq).FirstOrDefaultAsync();
            var highest = await removed.MaxAsync(m => m.Seq);
            await Between(db, botId, userId, 0, highest - 1).ExecuteDeleteAsync();
            stub = await Between(db, botId, userId, highest, highest).SingleAsync();
            MakeStub(stub, withKeyboard?.Content);
            stub.Direction = Direction.FromBot;
            stub.Delivery = null;
            stub.EditedAt = null;
            return (ChatError.None, [stub, .. quotes]);
        }, CancellationToken.None, activeOnly: false, ToJson);
        if (result != ChatError.None) return (result, 0, null);

        queue.Forget(botId, userId, 0, upTo);
        return (ChatError.None, upTo, stub is null ? null : ToJson(stub));
    }

    /// <summary>
    /// Q-10: call it after an update about this message is in the queue. A delete commits and then forgets; so either the delete finds
    /// the update, or this finds the delete.
    /// </summary>
    public async Task RecheckQueuedAsync(Message message)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var now = await db.Messages.AsNoTracking().FirstOrDefaultAsync(m => m.Id == message.Id && !m.Deleted);
        if (now is null) queue.Forget(message.BotId, message.UserId, message.Seq, message.Seq);
        else if (now.Content.ReplyTo is { } reply && reply.IsGone()) queue.Unquote(message.BotId, message.UserId, reply.Seq, reply.Seq);
    }

    /// <summary>
    /// REL-24. The stub keeps the reply keyboard of <paramref name="keyboardOf"/> with only its SVGs (REL-79).
    /// Q-10: a message that still waited for the bot will never reach it.
    /// </summary>
    private static void MakeStub(Message message, MessageContent? keyboardOf)
    {
        var content = new MessageContent { Text = "", ReplyKeyboard = keyboardOf?.ReplyKeyboard?.Copy() };
        MessageIcons.Keep(content, keyboardOf?.IconsByKey(), null);
        message.Deleted = true;
        message.Pinned = false;
        message.Content = content;
        if (message.Delivery == DeliveryState.Pending) message.Delivery = DeliveryState.NotDelivered;
    }

    private static IQueryable<Message> Between(RelayDb db, long botId, long userId, long from, long to) =>
        db.Messages.Where(m => m.BotId == botId && m.UserId == userId && m.Seq >= from && m.Seq <= to);

    /// <summary>REL-76: the kept messages that quote one of the removed messages <paramref name="from"/> to <paramref name="to"/>, now without its content.</summary>
    private static async Task<List<Message>> BlankQuotesAsync(
        RelayDb db, long botId, long userId, long from, long to, CancellationToken cancellationToken)
    {
        var quoting = await db.Messages
            .Where(m => m.BotId == botId && m.UserId == userId && !m.Deleted && (m.Seq < from || m.Seq > to)
                && m.Content.ReplyTo != null && m.Content.ReplyTo.Seq >= from && m.Content.ReplyTo.Seq <= to)
            .OrderBy(m => m.Seq)
            .ToListAsync(cancellationToken);
        quoting.RemoveAll(m => m.Content.ReplyTo!.IsGone());
        foreach (var message in quoting)
        {
            var content = message.Content.Copy();
            content.ReplyTo = content.ReplyTo!.WithoutContent();
            message.Content = content;
        }

        return quoting;
    }

    /// <summary>
    /// REL-30: the files this user sent on the removed messages <paramref name="from"/> to <paramref name="to"/> expire at once, but not one that
    /// another message of the bot still carries. The lock and <see cref="KeepsFileAsync"/> put a send of the same file before or after this.
    /// </summary>
    private static async Task ExpireFilesAsync(RelayDb db, long botId, long userId, long from, long to, IEnumerable<string?> fileIds)
    {
        var ids = fileIds.OfType<string>().ToList();
        if (ids.Count == 0) return;

        await db.Database.SqlQuery<string>(
            $"""SELECT id AS "Value" FROM relay.files WHERE id = ANY({ids.ToArray()}) ORDER BY id FOR UPDATE""").ToListAsync();
        var carried = await db.Messages
            .Where(m => m.BotId == botId && !m.Deleted && m.Content.File != null && ids.Contains(m.Content.File.Id)
                && !(m.UserId == userId && m.Seq >= from && m.Seq <= to))
            .Select(m => m.Content.File!.Id)
            .ToListAsync();
        await db.Files
            .Where(f => ids.Contains(f.Id) && !carried.Contains(f.Id) && f.BotId == botId && f.UserId == userId && !f.FromBot)
            .ExecuteUpdateAsync(set => set.SetProperty(f => f.ExpiresAt, f => f.CreatedAt));
    }

    /// <summary>REL-30: a message that sends a stored file again holds it, so a delete at the same moment sees this message or comes first.</summary>
    private async Task<bool> KeepsFileAsync(RelayDb db, string fileId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return (await db.Database.SqlQuery<int>(
            $"""SELECT 1 AS "Value" FROM relay.files WHERE id = {fileId} AND expires_at > {now} FOR SHARE""").ToListAsync(cancellationToken)).Count > 0;
    }

    /// <summary>REL-25: at most one pinned message per chat.</summary>
    public Task<ChatError> PinAsync(long botId, long userId, long seq, CancellationToken cancellationToken) =>
        ChangeAsync(botId, userId, async db =>
        {
            var message = await FindAsync(db, botId, userId, seq, cancellationToken);
            if (message is null) return (ChatError.MessageNotFound, []);
            if (message.Pinned) return (ChatError.None, []);

            var changed = await PinnedAsync(db, botId, userId, cancellationToken);
            foreach (var old in changed) old.Pinned = false;
            message.Pinned = true;
            changed.Add(message);
            return (ChatError.None, changed);
        }, cancellationToken);

    public Task<ChatError> UnpinAsync(long botId, long userId, CancellationToken cancellationToken) =>
        ChangeAsync(botId, userId, async db =>
        {
            var changed = await PinnedAsync(db, botId, userId, cancellationToken);
            foreach (var old in changed) old.Pinned = false;
            return (ChatError.None, changed);
        }, cancellationToken);

    /// <summary>REL-62: tells the user's open streams what the bot is doing (LIVE-11). Nothing is stored.</summary>
    public async Task<ChatError> ActAsync(long botId, long userId, string action, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.Memberships.AnyAsync(m => m.BotId == botId && m.UserId == userId && m.State == MembershipState.Active, cancellationToken))
            return ChatError.ChatNotActive;

        notifier.Publish(new ChatActed(botId, userId, action, options.CurrentValue.ChatActionSeconds));
        return ChatError.None;
    }

    /// <summary>
    /// REL-32: moves the read position forward, never past the newest message, and tells the user's other devices (LIVE-10).
    /// Returns the unread count, or null when the user has no chat with this bot.
    /// </summary>
    public async Task<int?> ReadAsync(long botId, long userId, long seq, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var changed = await db.Memberships
            .Where(m => m.BotId == botId && m.UserId == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(
                m => m.LastReadSeq,
                m => seq > m.LastReadSeq ? (seq < m.LastSeq ? seq : m.LastSeq) : m.LastReadSeq), cancellationToken);
        if (changed == 0) return null;

        var unread = await db.Memberships
            .Where(m => m.BotId == botId && m.UserId == userId)
            .Select(chat => db.Messages.Count(m => m.BotId == chat.BotId && m.UserId == chat.UserId
                && m.Direction == Direction.FromBot && !m.Deleted && m.Seq > chat.LastReadSeq))
            .FirstAsync(cancellationToken);
        notifier.Publish(new ChatRead(botId, userId, unread));
        return unread;
    }

    /// <summary>A file of this bot that has not expired, or null.</summary>
    public async Task<BotFile?> FindFileAsync(long botId, string fileId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = time.GetUtcNow();
        var file = await db.Files.AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && f.BotId == botId && f.ExpiresAt > now, cancellationToken);
        return file?.ToBot();
    }

    private ChatError CheckText(string text, bool withFile)
    {
        var limits = options.CurrentValue;
        if (withFile) return text.Length > limits.MaxCaptionLength ? ChatError.TextTooLong : ChatError.None;

        return string.IsNullOrEmpty(text) ? ChatError.TextEmpty
            : text.Length > limits.MaxTextLength ? ChatError.TextTooLong
            : ChatError.None;
    }

    /// <summary>REL-17: rows of button texts, inside the limits; the styles, when given, have exactly the shape of the rows and are known.</summary>
    private bool IsValid(List<List<string>>? keyboard, KeyboardOptions? keyboardOptions) =>
        keyboard is null
        || (IsValidShape(keyboard, text => text is not null && IsValidText(text))
            && IsIconShape(keyboard, keyboardOptions)
            && (keyboardOptions?.Styles is not { } styles
                || (styles.Count == keyboard.Count
                    && styles.Select((row, i) => row is not null && row.Count == keyboard[i].Count && row.TrueForAll(IsValidStyle)).All(ok => ok))));

    /// <summary>REL-79: the icons, when given, have the shape of the rows. <see cref="MessageIcons.Check"/> reads the icons themselves.</summary>
    private static bool IsIconShape(List<List<string>> rows, KeyboardOptions? options)
    {
        var icons = options?.Icons;
        var only = options?.IconOnly;
        if (icons is null && only is null) return true;
        if (icons?.Count != rows.Count || (only is not null && only.Count != rows.Count)) return false;
        for (var i = 0; i < rows.Count; i++)
            if (icons[i]?.Count != rows[i].Count || (only is not null && only[i]?.Count != rows[i].Count)) return false;
        return true;
    }

    /// <summary>REL-17, REL-20: no style, or one of the three the clients know.</summary>
    internal static bool IsValidStyle(string? style) => style is null or "success" or "danger" or "primary";

    /// <summary>REL-20: like a reply keyboard, and each button has exactly one of callback data, a web link and a switch query.</summary>
    private bool IsValid(List<List<InlineButton>>? keyboard)
    {
        if (keyboard is null) return true;

        var limits = options.CurrentValue;
        return IsValidShape(keyboard, button => button is not null && IsValidText(button.Text) && IsValidStyle(button.Style)
            && (button.CallbackData, button.Url, button.SwitchQuery) switch
            {
                ({ } data, null, null) => Encoding.UTF8.GetByteCount(data) is var bytes && bytes > 0 && bytes <= limits.MaxCallbackDataBytes,
                (null, { } url, null) => TextEntities.IsWebLink(url, limits),
                (null, null, { } query) => query.Length <= limits.MaxTextLength,
                _ => false,
            });
    }

    private bool IsValidShape<T>(List<List<T>> keyboard, Predicate<T> isValid) =>
        keyboard.TrueForAll(row => row is not null)
        && keyboard.Sum(row => row.Count) <= options.CurrentValue.MaxKeyboardButtons
        && keyboard.TrueForAll(row => row.TrueForAll(isValid));

    private bool IsValidText(string text) => text is { Length: > 0 } && text.Length <= options.CurrentValue.MaxButtonTextLength;

    private static bool Same(List<List<InlineButton>>? a, List<List<InlineButton>>? b) =>
        a is null || b is null ? a == b : a.Count == b.Count && a.Zip(b).All(rows => rows.First.SequenceEqual(rows.Second));

    private static bool Same(List<MessageEntity>? a, List<MessageEntity>? b) =>
        JsonSerializer.Serialize(MessageEntity.ToBot(a) ?? []) == JsonSerializer.Serialize(MessageEntity.ToBot(b) ?? []);

    /// <summary>REL-52: a copy of a message of this chat that is not deleted, or null.</summary>
    private static async Task<MessageReply?> FindReplyAsync(RelayDb db, long botId, long userId, long seq, CancellationToken cancellationToken)
    {
        var target = await db.Messages.AsNoTracking().FirstOrDefaultAsync(
            m => m.BotId == botId && m.UserId == userId && m.Seq == seq && !m.Deleted, cancellationToken);
        return target is null ? null : MessageReply.Of(target);
    }

    /// <summary>REL-28: saves a user's file to disk inside the size limit and the daily limit.</summary>
    private async Task<(ChatError, StoredFile?)> SaveUserFileAsync(
        long botId, long userId, UserUpload upload, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await files.SaveAsync(upload.Content, cancellationToken) is not var (id, size)) return (ChatError.FileTooBig, null);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var dayAgo = now.AddDays(-1);
        var used = await db.Files
            .Where(f => f.UserId == userId && !f.FromBot && f.CreatedAt > dayAgo)
            .SumAsync(f => f.Size, cancellationToken);
        if (used + size > options.CurrentValue.UserUploadMbPerDay * 1024L * 1024L)
        {
            files.Delete(id);
            return (ChatError.UploadLimit, null);
        }

        var type = FileStore.TypeOf(upload.ContentType, upload.Name);
        return (ChatError.None, NewFile(id, botId, userId, fromBot: false, KindOf(type, upload.VoiceSeconds), upload.Name, type, size, now, upload.VoiceSeconds));
    }

    /// <summary>REL-28: the kind of a user's file comes from its type.</summary>
    private static FileKind KindOf(string type, int? voiceSeconds) => type switch
    {
        "image/jpeg" or "image/png" or "image/gif" or "image/webp" => FileKind.Photo,
        _ when type.StartsWith("audio/", StringComparison.Ordinal) => voiceSeconds is null ? FileKind.Audio : FileKind.Voice,
        _ when type.StartsWith("video/", StringComparison.Ordinal) => FileKind.Video,
        _ => FileKind.Document,
    };

    private StoredFile NewFile(
        string id, long botId, long userId, bool fromBot, FileKind kind, string name, string type, long size, DateTimeOffset now,
        int? duration = null) => new()
    {
        Id = id,
        BotId = botId,
        UserId = userId,
        FromBot = fromBot,
        Kind = kind,
        Name = name,
        ContentType = type,
        Size = size,
        Duration = duration is >= 0 ? duration : null,
        CreatedAt = now,
        ExpiresAt = now.AddDays(options.CurrentValue.FileRetentionDays),
    };

    /// <summary>
    /// REL-06: takes the next sequence number of the chat and inserts the message in one transaction.
    /// REL-16: the message also takes the next version of the chat.
    /// LIVE-04: the event for the live streams is written in the same transaction, so the two never disagree.
    /// The lock on the membership row makes the numbers of one chat commit in order.
    /// REL-52: the reply target is read under that lock, so a message deleted meanwhile is never quoted.
    /// "Not active" means the chat gave no number (no active membership). Nothing is stored after an error.
    /// </summary>
    private async Task<(ChatError Error, Message? Message)> SaveAsync(
        Func<RelayDb, IQueryable<long>> nextSeq, Message message, StoredFile? newFile, long? replyTo, CancellationToken cancellationToken,
        bool allowWithoutReply = false)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var seq = await nextSeq(db).ToListAsync(cancellationToken);
        if (seq.Count == 0) return (ChatError.ChatNotActive, null);

        if (replyTo is { } target)
        {
            message.Content.ReplyTo = await FindReplyAsync(db, message.BotId, message.UserId, target, cancellationToken);
            if (message.Content.ReplyTo is null && !allowWithoutReply) return (ChatError.ReplyNotFound, null);
        }

        if (newFile is null && message.Content.File is { } again && !await KeepsFileAsync(db, again.Id, cancellationToken))
            return (ChatError.FileNotFound, null);

        message.Seq = seq[0];
        message.Version = await NextVersionAsync(db, message.BotId, message.UserId, cancellationToken);
        db.Messages.Add(message);
        if (newFile is not null) db.Files.Add(newFile);
        db.Outbox.Add(OutboxEvent.Of(new MessageChanged(message.BotId, message.UserId, ChatMessageJson.Of(message), New: true)));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        outbox.Wake();
        return (ChatError.None, message);
    }

    /// <summary>
    /// Runs one change of existing messages in a transaction, with the chat locked, so two changes of one chat
    /// (for example two pins) never mix. Each changed message gets the next version and an event (REL-16, LIVE-02).
    /// <paramref name="activeOnly"/> false: also a chat the user stopped (REL-74).
    /// </summary>
    private async Task<ChatError> ChangeAsync(
        long botId, long userId, Func<RelayDb, Task<(ChatError Error, List<Message> Changed)>> change,
        CancellationToken cancellationToken, bool activeOnly = true, Func<Message, ChatMessageJson>? toJson = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var state = await db.Database.SqlQuery<int>($"""
            SELECT state AS "Value" FROM relay.memberships WHERE bot_id = {botId} AND user_id = {userId} FOR UPDATE
            """).ToListAsync(cancellationToken);
        if (state.Count == 0 || (activeOnly && state[0] != (int)MembershipState.Active)) return ChatError.ChatNotActive;

        var (error, changed) = await change(db);
        if (error != ChatError.None || changed.Count == 0) return error;

        foreach (var message in changed)
        {
            message.Version = await NextVersionAsync(db, botId, userId, cancellationToken);
            db.Outbox.Add(OutboxEvent.Of(new MessageChanged(botId, userId, toJson?.Invoke(message) ?? ChatMessageJson.Of(message))));
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        outbox.Wake();
        return ChatError.None;
    }

    /// <summary>REL-64: a private bot is only its builder's; to anyone else it does not exist.</summary>
    private async Task<bool> IsPrivateToOthersAsync(long botId, long userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Bots.AnyAsync(b => b.Id == botId && b.Private && b.OwnerUserId != userId, cancellationToken);
    }

    internal static async Task<long> NextVersionAsync(RelayDb db, long botId, long userId, CancellationToken cancellationToken) =>
        (await db.Database.SqlQuery<long>($"""
            UPDATE relay.memberships SET last_version = last_version + 1
            WHERE bot_id = {botId} AND user_id = {userId}
            RETURNING last_version AS "Value"
            """).ToListAsync(cancellationToken))[0];

    private static Task<Message?> FindAsync(RelayDb db, long botId, long userId, long seq, CancellationToken cancellationToken) =>
        db.Messages.FirstOrDefaultAsync(
            m => m.BotId == botId && m.UserId == userId && m.Seq == seq && !m.Deleted, cancellationToken);

    private static Task<List<Message>> PinnedAsync(RelayDb db, long botId, long userId, CancellationToken cancellationToken) =>
        db.Messages.Where(m => m.BotId == botId && m.UserId == userId && m.Pinned).ToListAsync(cancellationToken);
}
