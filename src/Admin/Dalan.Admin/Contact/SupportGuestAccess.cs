using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Dalan.Admin.AdminApi;
using Dalan.Admin.Contracts;
using Dalan.Admin.Data;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Dalan.Admin.Contact;

public sealed class SupportGuestLink
{
    public long Id { get; set; }
    public long ConversationId { get; set; }
    public required string Email { get; set; }
    public required string TokenHash { get; set; }
    public string? ProtectedToken { get; set; }
    public IPAddress? Address { get; set; }
    public int? Port { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

internal sealed partial class SupportGuestAccess(
    IDataProtectionProvider protection, IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options,
    IEmailSender mail, IAccessLog accessLog, SupportChallenges challenges, IUserAdmin users,
    TimeProvider time, ILogger<SupportGuestAccess> logger)
{
    private sealed record VerifyRequest(string? Token);
    private sealed record ResendRequest(long Id, string? Email, Guid? ChallengeId, string? ChallengeAnswer);
    private readonly IDataProtector _links = protection.CreateProtector("Dalan.Support.Link");
    private readonly IDataProtector _sessions = protection.CreateProtector("Dalan.Support.Session");

    public async Task<SupportGuestLink?> QueueAsync(
        AdminDb db, long id, string email, IPAddress address, int port, CancellationToken cancellation)
    {
        await SupportChallenges.LockAsync(db, $"support-mail-address:{address}", cancellation);
        await SupportChallenges.LockAsync(db, $"support-mail-recipient:{email}", cancellation);
        var now = time.GetUtcNow();
        var limits = options.CurrentValue;
        var dayAgo = now.AddDays(-1);
        var recent = db.SupportGuestLinks.Where(l => l.CreatedAt > dayAgo && l.Address != null);
        if (await recent.CountAsync(l => l.Address == address, cancellation) >= limits.SupportVerifyPerAddressPerDay
            || await recent.CountAsync(l => l.Email == email, cancellation) >= limits.SupportVerifyPerRecipientPerDay)
            return null;
        var token = NewToken();
        var link = new SupportGuestLink
        {
            ConversationId = id, Email = email, TokenHash = Hash(token), ProtectedToken = _links.Protect(token),
            Address = address, Port = port, CreatedAt = now, ExpiresAt = now.AddMinutes(limits.SupportVerifyLinkMinutes),
            NextAttemptAt = now,
        };
        db.Add(link);
        await db.SaveChangesAsync(cancellation);
        return link;
    }

    /// <summary>Attempts one committed mail. The worker retries eligible jobs after a provider failure.</summary>
    public async Task DeliverAsync(long id, CancellationToken cancellation)
    {
        try { await DeliverCoreAsync(id, cancellation); }
#pragma warning disable CA1031 // A saved message must survive a failure in the mail or access-log provider.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        { LogDeliveryFailed(exception.GetType().Name); }
    }

    private async Task DeliverCoreAsync(long id, CancellationToken cancellation)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        var link = await db.SupportGuestLinks
            .FromSql($"SELECT * FROM admin.support_guest_links WHERE id = {id} FOR UPDATE SKIP LOCKED")
            .SingleOrDefaultAsync(cancellation);
        var now = time.GetUtcNow();
        if (link?.ProtectedToken is not { } payload || link.ExpiresAt <= now || link.NextAttemptAt > now) return;

        var token = _links.Unprotect(payload);
        var url = options.CurrentValue.SiteUrl.TrimEnd('/') + "/support/verify#token=" + token;
        if (await mail.SendSupportAsync(link.Email, null, url, cancellation))
        {
            link.ProtectedToken = null;
            await accessLog.RecordEmailAsync(link.Email, link.Address, link.Port.GetValueOrDefault(), cancellation);
        }
        else
        {
            var nextAttempt = now.AddSeconds(options.CurrentValue.SupportMailRetrySeconds);
            link.NextAttemptAt = nextAttempt;
        }
        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
    }

    public async Task<IResult> VerifyAsync(HttpContext http, SupportDispatch dispatch)
    {
        http.Response.Headers.CacheControl = "no-store";
        if ((await AdminJson.ReadAsync<VerifyRequest>(http))?.Token is not { Length: 43 } token)
            return BadLink();

        var cancellation = http.RequestAborted;
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        var hash = Hash(token);
        var link = await db.SupportGuestLinks
            .FromSql($"SELECT * FROM admin.support_guest_links WHERE token_hash = {hash} FOR UPDATE")
            .SingleOrDefaultAsync(cancellation);
        if (link is null || link.UsedAt != null || link.ExpiresAt <= now) return BadLink();

        await SupportChallenges.LockAsync(db, $"support-topic:{link.ConversationId}", cancellation);
        var topic = await db.ContactMessages.FirstOrDefaultAsync(m => m.Id == link.ConversationId && m.Email == link.Email, cancellation);
        if (topic is null) return BadLink();

        if (http.User.Identity?.IsAuthenticated == true)
        {
            var userId = AdminFilter.UserId(http);
            if ((topic.UserId != null && topic.UserId != userId) ||
                await users.VerifiedEmailAsync(userId, cancellation) != link.Email) return BadLink();
        }
        else if (topic.UserId != null)
        {
            return AdminJson.Error(401, "support_sign_in", "Sign in with the account that owns this conversation.");
        }

        link.UsedAt = now;
        link.ProtectedToken = null;
        var firstProof = topic.GuestVerifiedAt is null;
        var notice = topic.AwaitingGuestProof ? SupportDispatch.Queue(db, topic.Id, null, SupportJobKind.AdminNotice, now) : null;
        topic.AwaitingGuestProof = false;
        topic.GuestVerifiedAt ??= now;
        if (http.User.Identity?.IsAuthenticated == true)
            topic.UserId ??= AdminFilter.UserId(http);
        await db.SaveChangesAsync(cancellation);
        var waitingMail = firstProof
            ? await db.SupportJobs.Where(job => job.ConversationId == topic.Id && job.Kind == SupportJobKind.ReplyEmail)
                .ToListAsync(cancellation)
            : [];
        foreach (var job in waitingMail) job.NextAttemptAt = now;
        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);

        if (notice != null) await dispatch.TryAsync(notice.Id, cancellation);
        foreach (var job in waitingMail) await dispatch.TryAsync(job.Id, cancellation);
        if (http.User.Identity?.IsAuthenticated != true)
            SetCookie(http, topic.Id);
        return AdminJson.Ok(new { topic.Id });
    }

    public async Task<IResult> ResendAsync(HttpContext http, SupportGuestMail mailWorker)
    {
        http.Response.Headers.CacheControl = "no-store";
        var request = await AdminJson.ReadAsync<ResendRequest>(http);
        var address = SupportChallenges.AddressOf(http);
        var email = users.NormalizeEmail(request?.Email);
        var cancellation = http.RequestAborted;
        if (address is null || request is null || email is null) return AdminJson.BadRequest("Enter a valid contact email.");
        if (!await challenges.SpendAsync(request.ChallengeId, request.ChallengeAnswer, address, cancellation))
            return AdminJson.Error(400, "bad_challenge", "Complete the verification challenge.");

        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        var id = request.Id;
        if (await db.ContactMessages.AnyAsync(m => m.Id == id && m.UserId == null && m.Email == email, cancellation))
        {
            var link = await QueueAsync(db, id, email, address, http.Connection.RemotePort, cancellation);
            if (link != null)
            {
                await transaction.CommitAsync(cancellation);
                mailWorker.Wake();
            }
        }
        return Results.Accepted();
    }

    public void PrepareReturnLink(AdminDb db, ContactMessage topic, SupportJob job)
    {
        var now = time.GetUtcNow();
        var token = NewToken();
        var expires = now.AddMinutes(options.CurrentValue.SupportVerifyLinkMinutes);
        db.SupportGuestLinks.Add(new SupportGuestLink
        {
            ConversationId = topic.Id, Email = topic.Email, TokenHash = Hash(token),
            CreatedAt = now, ExpiresAt = expires, NextAttemptAt = now,
        });
        job.GuestLink = _links.Protect(token);
        job.ExpiresAt = expires;
    }

    public string ReturnUrl(string protectedToken) =>
        options.CurrentValue.SiteUrl.TrimEnd('/') + "/support/verify#token=" + _links.Unprotect(protectedToken);

    public bool CanRead(HttpContext http, long id)
    {
        if (http.User.Identity?.IsAuthenticated == true ||
            !http.Request.Cookies.TryGetValue(CookieName(id), out var value)) return false;
        try
        {
            var fields = _sessions.Unprotect(value).Split(':', 2);
            return fields.Length == 2 && fields[0] == IdText(id)
                && long.TryParse(fields[1], CultureInfo.InvariantCulture, out var expiry) && expiry > time.GetUtcNow().ToUnixTimeSeconds();
        }
        catch (CryptographicException) { return false; }
    }

    private void SetCookie(HttpContext http, long id)
    {
        var expiresAt = time.GetUtcNow().AddDays(options.CurrentValue.SupportGuestSessionDays);
        var value = _sessions.Protect(string.Create(CultureInfo.InvariantCulture, $"{id}:{expiresAt.ToUnixTimeSeconds()}"));
        http.Response.Cookies.Append(CookieName(id), value, new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = $"/api/support/guest/{IdText(id)}",
            MaxAge = TimeSpan.FromDays(options.CurrentValue.SupportGuestSessionDays), IsEssential = true,
        });
    }

    private static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
    private static string IdText(long id) => id.ToString(CultureInfo.InvariantCulture);
    private static string CookieName(long id) => $"dalan.support.{IdText(id)}";
    private static IResult BadLink() => AdminJson.Error(400, "bad_support_link", "This support link is expired or has already been used.");
    [LoggerMessage(LogLevel.Warning, "Support verification mail will retry ({Error}).")]
    private partial void LogDeliveryFailed(string error);
}
