using Dalan.Relay.ClientApi;
using Dalan.Relay.Data;
using Dalan.Relay.Live;
using Dalan.Relay.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Dalan.Relay.Chats;

/// <summary>
/// Writes whether user messages reached the bot. Each message leaves the queue once, so each id is written once.
/// Ids of button presses match no row: a press is not stored (REL-21).
/// </summary>
public sealed class DeliveryMarks(IDbContextFactory<RelayDb> dbFactory, OutboxWorker outbox)
{
    /// <summary>Q-03. A quiet update: no new version, no event (REL-31). A received message already shows its two ticks.</summary>
    public async Task MarkDeliveredAsync(IReadOnlyCollection<long> messageIds)
    {
        if (messageIds.Count == 0) return;

        await using var db = await dbFactory.CreateDbContextAsync();
        await db.Messages
            .Where(m => messageIds.Contains(m.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.Delivery, DeliveryState.Delivered));
    }

    /// <summary>Q-03 and REL-63: the bot got these from get-updates. Each "pending" one becomes "received" with a new version and an event.</summary>
    public Task MarkReceivedAsync(IReadOnlyCollection<long> messageIds) =>
        MarkAsync(messageIds, DeliveryState.Received);

    /// <summary>
    /// Q-02, Q-04, Q-07. REL-31: each message gets the next version of its chat and an event, so the user sees the mark.
    /// </summary>
    public Task MarkNotDeliveredAsync(IReadOnlyCollection<long> messageIds) =>
        MarkAsync(messageIds, DeliveryState.NotDelivered);

    /// <summary>
    /// REL-31: only a "pending" message changes, so a received one never becomes "not delivered" (Q-03) and each mark is made once.
    /// The chats are locked first, in id order: two of these never wait for each other, and a message that was deleted or cleared
    /// meanwhile (REL-74, REL-75) is read as it is now, so its old text never comes back in an event.
    /// </summary>
    private async Task MarkAsync(IReadOnlyCollection<long> messageIds, DeliveryState state)
    {
        if (messageIds.Count == 0) return;

        await using var db = await dbFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        long[] ids = [.. messageIds];
        await db.Database.SqlQuery<long>($"""
            SELECT bot_id AS "Value" FROM relay.memberships
            WHERE (bot_id, user_id) IN (
                SELECT m.bot_id, m.user_id FROM relay.messages m WHERE m.id = ANY({ids}) AND m.delivery = {(int)DeliveryState.Pending})
            ORDER BY bot_id, user_id
            FOR UPDATE
            """).ToListAsync();
        var messages = await db.Messages
            .Where(m => messageIds.Contains(m.Id) && m.Delivery == DeliveryState.Pending)
            .OrderBy(m => m.BotId).ThenBy(m => m.UserId).ThenBy(m => m.Id)
            .ToListAsync();
        if (messages.Count == 0) return;

        foreach (var message in messages)
        {
            message.Delivery = state;
            message.Version = await ChatService.NextVersionAsync(db, message.BotId, message.UserId, CancellationToken.None);
            db.Outbox.Add(OutboxEvent.Of(new MessageChanged(message.BotId, message.UserId, ChatMessageJson.Of(message))));
        }

        // REL-30: the bot never saw these files, so nobody needs them.
        var files = state == DeliveryState.NotDelivered
            ? messages.Where(m => m.Content.File is not null).Select(m => m.Content.File!.Id).ToList()
            : [];
        if (files.Count > 0)
            await db.Files.Where(f => files.Contains(f.Id)).ExecuteUpdateAsync(set => set.SetProperty(f => f.ExpiresAt, f => f.CreatedAt));

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        outbox.Wake();
    }
}
