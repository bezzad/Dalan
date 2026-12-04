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
    private sealed record ReplyRequest(string? Text);
    private sealed record MessageJson(long? Id, string Text, DateTimeOffset At, bool FromSupport);
    private sealed record TopicJson(long Id, string? Subject, string Preview, DateTimeOffset UpdatedAt, bool Resolved, bool Unread);

    public static void MapSupport(this IEndpointRouteBuilder endpoints)
    {
        var user = endpoints.MapGroup("/api/support").RequireAuthorization().AddEndpointFilter<SupportAccount>();
        user.MapGet("", ListAsync);
        user.MapGet("/{id:long}", ReadAsync);
        user.MapPost("/{id:long}/replies", ReplyAsync);

        var admin = endpoints.MapGroup("/api/admin/support").RequireAuthorization().AddEndpointFilter<AdminFilter>();
        admin.MapGet("/{id:long}", ReadAdminAsync);
    }

    private static async Task<IResult> ListAsync(
        HttpContext http, IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options, long? before)
    {
        var userId = AdminFilter.UserId(http);
        var cancellation = http.RequestAborted;
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        var topics = await db.ContactMessages.AsNoTracking()
            .Where(m => m.UserId == userId && (before == null || m.Id < before))
            .OrderByDescending(m => m.Id)
            .Take(options.CurrentValue.PageSize)
            .Select(m => new TopicJson(m.Id, m.Subject,
                m.Replies.OrderByDescending(r => r.Id).Select(r => r.Text).FirstOrDefault() ?? m.Text,
                m.UpdatedAt ?? m.At, m.ResolvedAt != null, m.OwnerUnread))
            .ToListAsync(cancellation);
        return AdminJson.Ok(new RowsResponse<TopicJson>(topics));
    }

    private static Task<IResult> ReadAsync(
        long id, long? before, HttpContext http, IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options) =>
        ReadHistoryAsync(id, before, AdminFilter.UserId(http), dbFactory, options.CurrentValue.PageSize, http.RequestAborted);

    private static Task<IResult> ReadAdminAsync(
        long id, long? before, HttpContext http, IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options) =>
        ReadHistoryAsync(id, before, null, dbFactory, options.CurrentValue.PageSize, http.RequestAborted);

    private static async Task<IResult> ReadHistoryAsync(
        long id, long? before, long? ownerId, IDbContextFactory<AdminDb> dbFactory, int pageSize, CancellationToken cancellation)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        var topic = await db.ContactMessages.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id && !m.AwaitingGuestProof && (ownerId == null || m.UserId == ownerId), cancellation);
        if (topic is null) return Missing();

        var replies = await db.SupportReplies.AsNoTracking()
            .Where(r => r.ConversationId == id && (before == null || r.Id < before))
            .OrderByDescending(r => r.Id)
            .Take(pageSize + 1)
            .Select(r => new MessageJson(r.Id, r.Text, r.At, r.AdminId != null))
            .ToListAsync(cancellation);
        long? older = null;
        if (replies.Count > pageSize)
        {
            replies.RemoveAt(pageSize);
            older = replies[^1].Id;
        }
        replies.Reverse();
        if (older is null)
            replies.Insert(0, new MessageJson(null, topic.Text, topic.At, false));

        return AdminJson.Ok(new
        {
            topic.Id, topic.Subject, Resolved = topic.ResolvedAt != null,
            Sender = ownerId == null ? new { topic.UserId, topic.Email } : null,
            Messages = replies, Before = older,
        });
    }

    private static async Task<IResult> ReplyAsync(
        long id, HttpContext http, IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options,
        TimeProvider time)
    {
        var userId = AdminFilter.UserId(http);
        var cancellation = http.RequestAborted;
        var text = (await AdminJson.ReadAsync<ReplyRequest>(http))?.Text?.Trim() ?? "";
        if (text.Length == 0 || text.Length > options.CurrentValue.ContactMaxLength)
            return AdminJson.Error(StatusCodes.Status400BadRequest, "bad_text", "Send a message within the text limit.");

        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        var now = time.GetUtcNow();
        var updated = await db.ContactMessages.Where(m => m.Id == id && m.UserId == userId && !m.AwaitingGuestProof)
            .ExecuteUpdateAsync(set => set
                .SetProperty(m => m.Read, false)
                .SetProperty(m => m.ResolvedAt, (DateTimeOffset?)null)
                .SetProperty(m => m.UpdatedAt, now), cancellation);
        if (updated == 0) return Missing();

        var reply = new SupportReply { ConversationId = id, Text = text, At = now };
        db.SupportReplies.Add(reply);
        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        return AdminJson.Ok(new MessageJson(reply.Id, reply.Text, reply.At, false));
    }

    private static IResult Missing() => AdminJson.NotFound("conversation_not_found", "There is no conversation with this id.");
}
