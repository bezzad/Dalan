using System.Globalization;
using Dalan.Admin.Data;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.Contact;

public enum SupportJobKind { AdminNotice, OwnerNotice, ReplyEmail }

public sealed class SupportJob
{
    public long Id { get; set; }
    public long ConversationId { get; set; }
    public long? ReplyId { get; set; }
    public SupportJobKind Kind { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string? GuestLink { get; set; }
}

/// <summary>Deliver a saved support message without tying its lifetime to push or SMTP.</summary>
internal sealed partial class SupportDispatch(
    IDbContextFactory<AdminDb> dbFactory, IUserDirectory accounts, IUserAdmin emails, IInbox inbox, IEmailSender mail,
    SupportGuestAccess guest, IOptionsMonitor<AdminOptions> options, TimeProvider time, ILogger<SupportDispatch> logger)
{
    internal static SupportJob Queue(AdminDb db, long id, long? replyId, SupportJobKind kind, DateTimeOffset now)
    {
        var job = new SupportJob { ConversationId = id, ReplyId = replyId, Kind = kind, NextAttemptAt = now };
        db.Add(job);
        return job;
    }

    public async Task TryAsync(long id, CancellationToken cancellation)
    {
        try { await DeliverAsync(id, cancellation); }
#pragma warning disable CA1031 // An already-saved message survives an unavailable delivery channel.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        { LogFailure(exception.GetType().Name); }
    }

    private async Task DeliverAsync(long id, CancellationToken cancellation)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        var job = await db.SupportJobs.FromSql($"SELECT * FROM admin.support_jobs WHERE id = {id} FOR UPDATE SKIP LOCKED")
            .SingleOrDefaultAsync(cancellation);
        var now = time.GetUtcNow();
        if (job is null || job.NextAttemptAt > now) return;

        var topic = await db.ContactMessages.AsNoTracking().SingleAsync(m => m.Id == job.ConversationId, cancellation);
        var reply = job.ReplyId is { } replyId
            ? await db.SupportReplies.AsNoTracking().SingleAsync(r => r.Id == replyId, cancellation) : null;
        var settings = options.CurrentValue;
        var text = reply?.Text ?? topic.Text;
        var key = string.Create(CultureInfo.InvariantCulture, $"support:{job.Id}");
        var route = string.Create(CultureInfo.InvariantCulture, $"/support/{topic.Id}");
        switch (job.Kind)
        {
            case SupportJobKind.AdminNotice:
                var profile = topic.UserId is { } account ? await accounts.FindAsync(account, cancellation) : null;
                var who = profile == null ? "مهمان" : string.Create(CultureInfo.InvariantCulture, $"{profile.DisplayName} (شناسه {profile.Id})");
                var adminPath = string.Create(CultureInfo.InvariantCulture, $"/dashboard/admin/messages/{topic.Id}");
                foreach (var admin in await accounts.AdminIdsAsync(cancellation))
                    await inbox.AddSupportAsync(admin, $"پیام تماس جدید: {topic.Email}", $"{who} · {Preview(text, settings)}",
                        adminPath, string.Create(CultureInfo.InvariantCulture, $"{key}:{admin}"), cancellation);
                break;
            case SupportJobKind.OwnerNotice:
                if (topic.UserId is { } owner)
                    await inbox.AddSupportAsync(owner, "پاسخ پشتیبانی دالان", Preview(text, settings), route, key, cancellation);
                break;
            case SupportJobKind.ReplyEmail:
                if (job.ExpiresAt is { } expires && expires <= now) break;
                var address = topic.UserId is { } userId
                    ? await emails.VerifiedEmailAsync(userId, cancellation)
                    : topic.GuestVerifiedAt != null ? topic.Email : null;
                if (address is null && topic.UserId is null)
                {
                    // Older contact messages have an email address but no proof of ownership.
                    // Give the guest a verification link before sending any reply text.
                    var active = await db.SupportGuestLinks.AnyAsync(l => l.ConversationId == topic.Id && l.UsedAt == null
                        && l.ExpiresAt > now, cancellation);
                    var proof = active || job.ExpiresAt != null ? null
                        : await guest.QueueAsync(db, topic.Id, topic.Email, topic.Address, topic.Port.GetValueOrDefault(), cancellation);
                    job.NextAttemptAt = now.AddSeconds(settings.SupportMailRetrySeconds);
                    job.ExpiresAt ??= now.AddDays(settings.SupportPendingDays);
                    await db.SaveChangesAsync(cancellation);
                    await transaction.CommitAsync(cancellation);
                    if (proof != null) await guest.DeliverAsync(proof.Id, cancellation);
                    return;
                }
                if (address is null) break;
                var link = settings.SiteUrl.TrimEnd('/') + route;
                if (topic.UserId is null)
                {
                    if (job.GuestLink == null)
                    {
                        guest.PrepareReturnLink(db, topic, job);
                        await db.SaveChangesAsync(cancellation);
                        await transaction.CommitAsync(cancellation);
                        // The token is usable before SMTP hands out the link.
                        await DeliverAsync(id, cancellation);
                        return;
                    }
                    link = guest.ReturnUrl(job.GuestLink);
                }

                if (!await mail.SendSupportAsync(address, text, link, cancellation))
                {
                    job.NextAttemptAt = now.AddSeconds(settings.SupportMailRetrySeconds);
                    job.ExpiresAt ??= now.AddDays(settings.SupportPendingDays);
                    await db.SaveChangesAsync(cancellation);
                    await transaction.CommitAsync(cancellation);
                    return;
                }
                break;
        }

        db.Remove(job);
        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
    }

    private static string Preview(string text, AdminOptions options)
    {
        var length = Math.Min(text.Length, Math.Max(1, options.ContactNoticeLength));
        if (length == text.Length) return text;
        if (char.IsHighSurrogate(text[length - 1])) length--;
        return text[..length] + "…";
    }

    [LoggerMessage(LogLevel.Warning, "Support delivery will retry ({Error}).")]
    private partial void LogFailure(string error);
}
