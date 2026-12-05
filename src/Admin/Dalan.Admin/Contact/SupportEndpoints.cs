using System.Globalization;
using Dalan.Admin.AdminApi;
using Dalan.Admin.Contracts;
using Dalan.Admin.Data;
using Dalan.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.Contact;

/// <summary>Claim guest history from account proof before the first support read, on any device.</summary>
internal sealed class SupportAccount(IUserAdmin users, IAccessLog accessLog, IDbContextFactory<AdminDb> dbFactory) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var id = AdminFilter.UserId(http);
        var cancellation = http.RequestAborted;
        await accessLog.RecordAsync(AccessActor.User, id, http.Connection.RemoteIpAddress, http.Connection.RemotePort, cancellation);
        if (await users.VerifiedEmailAsync(id, cancellation) is { } email)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellation);
            await db.ContactMessages.Where(m => m.UserId == null && !m.AwaitingGuestProof && m.GuestVerifiedAt != null && m.Email == email)
                .ExecuteUpdateAsync(set => set.SetProperty(m => m.UserId, id), cancellation);
        }
        return await next(context);
    }
}

internal static class SupportEndpoints
{
    private sealed record ReplyRequest(string? Text, Guid? RequestId);
    private sealed record ResolveRequest(bool? Resolved);
    private sealed record MessageJson(long? Id, string Text, DateTimeOffset At, bool FromSupport);
    private sealed record TopicJson(long Id, string? Subject, string Preview, DateTimeOffset UpdatedAt, bool Resolved, bool Unread,
        long? UserId, string? Email);

    public static void MapSupport(this IEndpointRouteBuilder endpoints)
    {
        var support = endpoints.MapGroup("/api/support").AddEndpointFilter(NoStore);
        support.MapPost("/challenge", (HttpContext http, SupportChallenges challenge) => challenge.IssueAsync(http));
        support.MapGet("/challenge/{id:guid}/image", (Guid id, HttpContext http, SupportChallenges challenge) => challenge.MediaAsync(id, false, http));
        support.MapGet("/challenge/{id:guid}/audio", (Guid id, HttpContext http, SupportChallenges challenge) => challenge.MediaAsync(id, true, http));

        var guest = support.MapGroup("/guest");
        guest.MapPost("/verify", (HttpContext http, SupportGuestAccess access, SupportDispatch dispatch) => access.VerifyAsync(http, dispatch));
        guest.MapPost("/resend", (HttpContext http, SupportGuestAccess access, SupportGuestMail mail) => access.ResendAsync(http, mail));
        guest.MapGet("/{id:long}", ReadGuestAsync);
        guest.MapPost("/{id:long}/replies", ReplyGuestAsync);

        var user = support.MapGroup("").RequireAuthorization().AddEndpointFilter<SupportAccount>();
        user.MapGet("", (long? before, HttpContext http, IDbContextFactory<AdminDb> db, IOptionsMonitor<AdminOptions> options) =>
            ListAsync(AdminFilter.UserId(http), before, db, options.CurrentValue.PageSize, http.RequestAborted));
        user.MapGet("/{id:long}", (long id, long? before, HttpContext http, IDbContextFactory<AdminDb> db, IOptionsMonitor<AdminOptions> options) =>
            ReadHistoryAsync(id, before, AdminFilter.UserId(http), false, db, options.CurrentValue.PageSize, http.RequestAborted));
        user.MapPost("/{id:long}/replies", ReplyAsync);

        var admin = endpoints.MapGroup("/api/admin/support").RequireAuthorization().AddEndpointFilter<AdminFilter>().AddEndpointFilter(NoStore);
        admin.MapGet("", (long? before, HttpContext http, IDbContextFactory<AdminDb> db, IOptionsMonitor<AdminOptions> options) =>
            ListAsync(null, before, db, options.CurrentValue.PageSize, http.RequestAborted));
        admin.MapGet("/{id:long}", (long id, long? before, HttpContext http, IDbContextFactory<AdminDb> db, IOptionsMonitor<AdminOptions> options) =>
            ReadHistoryAsync(id, before, null, false, db, options.CurrentValue.PageSize, http.RequestAborted));
        admin.MapPost("/{id:long}/replies", ReplyAdminAsync);
        admin.MapPost("/{id:long}/status", ResolveAsync);
    }

    private static ValueTask<object?> NoStore(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        return next(context);
    }

    private static async Task<IResult> ListAsync(
        long? userId, long? before, IDbContextFactory<AdminDb> dbFactory, int pageSize, CancellationToken cancellation)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        var rows = db.ContactMessages.AsNoTracking().Where(m => !m.AwaitingGuestProof && (userId == null || m.UserId == userId));
        if (before is { } cursor)
        {
            var edge = await rows.Where(m => m.Id == cursor).Select(m => (DateTimeOffset?)(m.UpdatedAt ?? m.At)).SingleOrDefaultAsync(cancellation);
            if (edge is null) return Missing();
            rows = rows.Where(m => (m.UpdatedAt ?? m.At) < edge || ((m.UpdatedAt ?? m.At) == edge && m.Id < cursor));
        }
        var admin = userId is null;
        var topics = await rows.OrderByDescending(m => m.UpdatedAt ?? m.At).ThenByDescending(m => m.Id).Take(pageSize)
            .Select(m => new TopicJson(m.Id, m.Subject, m.Replies.OrderByDescending(r => r.Id).Select(r => r.Text).FirstOrDefault() ?? m.Text,
                m.UpdatedAt ?? m.At, m.ResolvedAt != null, admin ? !m.Read : m.OwnerUnread, admin ? m.UserId : null, admin ? m.Email : null))
            .ToListAsync(cancellation);
        return AdminJson.Ok(new RowsResponse<TopicJson>(topics));
    }

    private static Task<IResult> ReadGuestAsync(
        long id, long? before, HttpContext http, SupportGuestAccess access, IDbContextFactory<AdminDb> dbFactory,
        IOptionsMonitor<AdminOptions> options) =>
        access.CanRead(http, id)
            ? ReadHistoryAsync(id, before, null, true, dbFactory, options.CurrentValue.PageSize, http.RequestAborted)
            : Task.FromResult(Missing());

    private static IQueryable<ContactMessage> Visible(AdminDb db, long id, long? ownerId, bool guest) =>
        db.ContactMessages.Where(m => m.Id == id && !m.AwaitingGuestProof
            && (guest ? m.UserId == null && m.GuestVerifiedAt != null : ownerId == null || m.UserId == ownerId));

    private static async Task<IResult> ReadHistoryAsync(
        long id, long? before, long? ownerId, bool guest, IDbContextFactory<AdminDb> dbFactory, int pageSize, CancellationToken cancellation)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        var topic = await Visible(db, id, ownerId, guest).AsNoTracking().SingleOrDefaultAsync(cancellation);
        if (topic is null) return Missing();

        var replies = await db.SupportReplies.AsNoTracking().Where(r => r.ConversationId == id && (before == null || r.Id < before))
            .OrderByDescending(r => r.Id).Take(pageSize + 1)
            .Select(r => new MessageJson(r.Id, r.Text, r.At, r.AdminId != null)).ToListAsync(cancellation);
        long? older = null;
        if (replies.Count > pageSize)
        {
            replies.RemoveAt(pageSize);
            older = replies[^1].Id;
        }
        if (before == null && ownerId != null && topic.OwnerUnread)
        {
            var latest = replies.Count > 0 ? replies[0].Id : null;
            await Visible(db, id, ownerId, false).Where(m => !m.Replies.Any(r => latest == null || r.Id > latest))
                .ExecuteUpdateAsync(set => set.SetProperty(m => m.OwnerUnread, false), cancellation);
        }
        replies.Reverse();
        if (older is null) replies.Insert(0, new MessageJson(null, topic.Text, topic.At, false));

        return AdminJson.Ok(new
        {
            topic.Id, topic.Subject, Resolved = topic.ResolvedAt != null, topic.Read,
            Sender = ownerId == null && !guest ? new { topic.UserId, topic.Email, topic.GuestVerifiedAt } : null,
            Messages = replies, Before = older,
        });
    }

    private static Task<IResult> ReplyAsync(
        long id, HttpContext http, IDbContextFactory<AdminDb> db, IOptionsMonitor<AdminOptions> options, TimeProvider time, SupportDispatch dispatch) =>
        AppendAsync(id, AdminFilter.UserId(http), null, false, http, db, options.CurrentValue, time, dispatch);

    private static Task<IResult> ReplyGuestAsync(
        long id, HttpContext http, SupportGuestAccess access, IDbContextFactory<AdminDb> db,
        IOptionsMonitor<AdminOptions> options, TimeProvider time, SupportDispatch dispatch) =>
        access.CanRead(http, id)
            ? AppendAsync(id, null, null, true, http, db, options.CurrentValue, time, dispatch)
            : Task.FromResult(Missing());

    private static Task<IResult> ReplyAdminAsync(
        long id, HttpContext http, IDbContextFactory<AdminDb> db, IOptionsMonitor<AdminOptions> options, TimeProvider time, SupportDispatch dispatch) =>
        AppendAsync(id, null, AdminFilter.UserId(http), false, http, db, options.CurrentValue, time, dispatch);

    private static async Task<IResult> AppendAsync(
        long id, long? ownerId, long? adminId, bool guest, HttpContext http, IDbContextFactory<AdminDb> dbFactory,
        AdminOptions options, TimeProvider time, SupportDispatch dispatch)
    {
        var cancellation = http.RequestAborted;
        var request = await AdminJson.ReadAsync<ReplyRequest>(http);
        var text = request?.Text?.Trim() ?? "";
        if (text.Length == 0 || text.Length > options.ContactMaxLength)
            return AdminJson.Error(400, "bad_text", "Send a message within the text limit.");

        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        await SupportChallenges.LockAsync(db, $"support-topic:{id}", cancellation);
        var topic = await Visible(db, id, ownerId, guest).SingleOrDefaultAsync(cancellation);
        if (topic is null) return Missing();

        var now = time.GetUtcNow();
        var requestId = request?.RequestId;
        var replies = db.SupportReplies.Where(r => r.ConversationId == id);
        var reply = requestId is { } key
            ? await replies.FirstOrDefaultAsync(r => r.RequestId == key && r.AdminId == adminId, cancellation) : null;
        if (reply == null && adminId is null)
        {
            var from = now.AddDays(-1);
            if (await replies.CountAsync(r => r.AdminId == null && r.At > from, cancellation) >= options.SupportRepliesPerTopicPerDay)
                return AdminJson.Error(429, "too_many_messages", "This conversation has reached the daily reply limit.");
        }
        if (reply == null)
        {
            reply = new SupportReply { ConversationId = id, Text = text, At = now, AdminId = adminId, RequestId = requestId };
            db.SupportReplies.Add(reply);
            topic.UpdatedAt = now;
            if (adminId is null)
            {
                topic.ResolvedAt = null;
                topic.Read = false;
            }
            else
            {
                topic.Read = true;
                topic.OwnerUnread = true;
            }
            await db.SaveChangesAsync(cancellation);
            if (adminId is null) SupportDispatch.Queue(db, id, reply.Id, SupportJobKind.AdminNotice, now);
            else
            {
                if (topic.UserId != null) SupportDispatch.Queue(db, id, reply.Id, SupportJobKind.OwnerNotice, now);
                SupportDispatch.Queue(db, id, reply.Id, SupportJobKind.ReplyEmail, now);
            }
            await db.SaveChangesAsync(cancellation);
        }
        var jobs = await db.SupportJobs.Where(job => job.ReplyId == reply.Id).Select(job => job.Id).ToListAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        foreach (var job in jobs) await dispatch.TryAsync(job, cancellation);

        return AdminJson.Ok(new MessageJson(reply.Id, reply.Text, reply.At, reply.AdminId != null));
    }

    private static async Task<IResult> ResolveAsync(
        long id, HttpContext http, IDbContextFactory<AdminDb> dbFactory, IAuditLog audit, TimeProvider time)
    {
        if ((await AdminJson.ReadAsync<ResolveRequest>(http))?.Resolved is not { } resolved)
            return AdminJson.BadRequest("Send a resolved status.");
        var cancellation = http.RequestAborted;
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        var now = time.GetUtcNow();
        var count = await Visible(db, id, null, false).ExecuteUpdateAsync(set =>
            set.SetProperty(m => m.ResolvedAt, resolved ? now : (DateTimeOffset?)null), cancellation);
        if (count == 0) return Missing();
        await audit.RecordAsync(AdminFilter.UserId(http), resolved ? "support.resolve" : "support.reopen",
            string.Create(CultureInfo.InvariantCulture, $"conversation {id}"), null, cancellation);
        return AdminJson.Ok(new { Resolved = resolved });
    }

    private static IResult Missing() => AdminJson.NotFound("conversation_not_found", "There is no conversation with this id.");
}
