using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Dalan.Admin.Contracts;
using Dalan.Notification.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Dalan.Notification.Inbox;

internal sealed record NoticeJson(long Id, string Title, string Text, string? Link, DateTimeOffset At, bool Read);

/// <summary><see cref="More"/>: there are older notices (ask with before=the last id).</summary>
internal sealed record InboxJson(IEnumerable<NoticeJson> Notices, int Unread, bool More);

/// <summary>Either <see cref="UpTo"/> (mark read every notice up to it) or <see cref="Ids"/> with <see cref="Read"/> (true when left out).</summary>
internal sealed record ReadRequest(long? UpTo, long[]? Ids, bool? Read);

internal sealed record ErrorJson(string Error, string Message);

/// <summary>NTF-12: the user's own inbox. Only with a session; each call writes the access log (ADM-01).</summary>
internal static class InboxEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static void MapInbox(this IEndpointRouteBuilder endpoints)
    {
        var inbox = endpoints.MapGroup("/api/inbox").RequireAuthorization().AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            await http.RequestServices.GetRequiredService<IAccessLog>().RecordAsync(AccessActor.User,
                UserId(http), http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
            return await next(context);
        });
        inbox.MapGet("", ListAsync);
        inbox.MapPost("/read", ReadAsync);
        inbox.MapDelete("/{id:long}", DeleteAsync);
        inbox.MapDelete("", ClearAsync);
    }

    /// <summary>"sub" is the standard JWT claim; Identity puts the user id there.</summary>
    private static long UserId(HttpContext http) => long.Parse(http.User.FindFirstValue("sub")!, CultureInfo.InvariantCulture);

    /// <summary>Newest first; <paramref name="before"/> gives the next page; <paramref name="unread"/> true lists only the unread ones (the bell).</summary>
    private static async Task<IResult> ListAsync(
        long? before, bool? unread, HttpContext http, IDbContextFactory<NotificationDb> dbFactory, IOptionsMonitor<NotificationOptions> options)
    {
        var userId = UserId(http);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var mine = db.Inbox.AsNoTracking().Where(n => n.UserId == userId);
        var size = options.CurrentValue.InboxPageSize;
        var onlyUnread = unread == true;
        var page = await mine.Where(n => (before == null || n.Id < before) && (!onlyUnread || !n.Read))
            .OrderByDescending(n => n.Id)
            .Take(size + 1)
            .Select(n => new NoticeJson(n.Id, n.Title, n.Text, n.Link, n.CreatedAt, n.Read))
            .ToListAsync(http.RequestAborted);
        var unreadCount = await mine.CountAsync(n => !n.Read, http.RequestAborted);
        return Results.Json(new InboxJson(page.Take(size), unreadCount, page.Count > size), Json);
    }

    /// <summary>Marks the user's notices up to this id read, or the chosen ones read or unread.</summary>
    private static async Task<IResult> ReadAsync(
        HttpContext http, IDbContextFactory<NotificationDb> dbFactory, IOptionsMonitor<NotificationOptions> options)
    {
        ReadRequest? body;
        try
        {
            body = await http.Request.ReadFromJsonAsync<ReadRequest>(Json, http.RequestAborted);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            body = null;
        }

        var userId = UserId(http);
        if (body?.UpTo is { } upTo && body.Ids is null)
        {
            await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
            await db.Inbox.Where(n => n.UserId == userId && n.Id <= upTo && !n.Read)
                .ExecuteUpdateAsync(set => set.SetProperty(n => n.Read, true), http.RequestAborted);
            return Results.NoContent();
        }

        if (body is { UpTo: null, Ids: { Length: > 0 } ids } && ids.Length <= options.CurrentValue.InboxPageSize)
        {
            var read = body.Read ?? true;
            await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
            await db.Inbox.Where(n => n.UserId == userId && ids.Contains(n.Id) && n.Read != read)
                .ExecuteUpdateAsync(set => set.SetProperty(n => n.Read, read), http.RequestAborted);
            return Results.NoContent();
        }

        return Results.Json(new ErrorJson("bad_request",
            """Send JSON like {"up_to": 12} or {"ids": [12, 9], "read": false} with Content-Type application/json."""),
            Json, statusCode: StatusCodes.Status400BadRequest);
    }

    /// <summary>Deletes one of the user's own notices.</summary>
    private static async Task<IResult> DeleteAsync(long id, HttpContext http, IDbContextFactory<NotificationDb> dbFactory)
    {
        var userId = UserId(http);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var deleted = await db.Inbox.Where(n => n.UserId == userId && n.Id == id).ExecuteDeleteAsync(http.RequestAborted);
        return deleted > 0 ? Results.NoContent()
            : Results.Json(new ErrorJson("not_found", "No such notice in your inbox."), Json, statusCode: StatusCodes.Status404NotFound);
    }

    /// <summary>Clears the inbox up to this id, so a notice that came after the page was drawn stays.</summary>
    private static async Task<IResult> ClearAsync([FromQuery(Name = "up_to")] long? upTo, HttpContext http, IDbContextFactory<NotificationDb> dbFactory)
    {
        if (upTo is not { } last)
        {
            return Results.Json(new ErrorJson("bad_request", "Send the newest id shown, like DELETE /api/inbox?up_to=12."),
                Json, statusCode: StatusCodes.Status400BadRequest);
        }

        var userId = UserId(http);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        await db.Inbox.Where(n => n.UserId == userId && n.Id <= last).ExecuteDeleteAsync(http.RequestAborted);
        return Results.NoContent();
    }
}
