using System.Security.Claims;
using Dalan.Admin.Contracts;
using Dalan.Identity.Codes;
using Dalan.Identity.Data;
using Dalan.Identity.EmailLogin;
using Dalan.Identity.GitHubLogin;
using Dalan.Identity.Passwords;
using Dalan.Identity.Sessions;
using Dalan.Identity.SmsLogin;
using Dalan.Identity.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Dalan.Identity.Merge;

/// <summary>Link a login way (AUTH-30) and merge two accounts of one person (AUTH-31 to AUTH-34). Sessions only, never an access key.</summary>
internal static class MergeEndpoints
{
    /// <summary>AUTH-60: <see cref="NoMerge"/> (the login of an app) refuses an address of another account instead of a merge.</summary>
    private sealed record EmailRequest(string? Email, string? Code, bool? NoMerge);

    private sealed record MergeRequest(string? Code);

    private sealed record LinkRequest(string? Token);

    public static void MapMerge(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/account/merge", GetAsync).RequireAuthorization();
        endpoints.MapPost("/api/account/merge", MergeAsync).RequireAuthorization();
        endpoints.MapDelete("/api/account/merge", DropAsync).RequireAuthorization();
        endpoints.MapPost("/api/account/email", LinkEmailAsync).RequireAuthorization();
        endpoints.MapPost("/api/auth/email/link", ProveByLinkAsync);
        endpoints.MapGet("/api/account/github", LinkGitHubAsync).RequireAuthorization();
    }

    /// <summary>AUTH-26, AUTH-30, AUTH-31: the proof is done and the way belongs to another account: a pending merge.</summary>
    public static async Task<IResult> OfferAsync(
        HttpContext http, SessionTokens sessions, AccountMerger merger, long userId, long otherUserId, string way)
    {
        if (await sessions.SessionIdAsync(http, userId) is not { } sessionId) return AuthJson.Unauthorized();
        await merger.OfferAsync(sessionId, userId, otherUserId, way, http.RequestAborted);
        return AuthJson.Error(StatusCodes.Status409Conflict, "merge_needed",
            $"This {WayName(way)} belongs to another Dalan account, and you proved it is yours. " +
            "GET /api/account/merge shows the merge; POST it to merge the two accounts, or DELETE it to cancel.");
    }

    private static async Task<IResult> GetAsync(HttpContext http, SessionTokens sessions, AccountMerger merger)
    {
        var userId = SessionTokens.UserId(http.User);
        if (await sessions.SessionIdAsync(http, userId) is not { } sessionId) return AuthJson.Unauthorized();
        return await merger.PlanAsync(sessionId, userId, http.RequestAborted) is { } plan ? AuthJson.Ok(plan) : NoMerge();
    }

    /// <summary>
    /// AUTH-34: the person is then logged in as the kept account. SEC-15: a merge with an admin needs the admin's code
    /// in <c>{"code": "..."}</c>; then the session is the admin's, who just gave the second factor.
    /// </summary>
    private static async Task<IResult> MergeAsync(
        HttpContext http, SessionTokens sessions, AccountMerger merger, UserAdmin users, PasswordTries tries, SecurityLog log,
        IAccessLog accessLog)
    {
        var userId = SessionTokens.UserId(http.User);
        // ADM-01: this door knows its caller.
        await accessLog.RecordAsync(AccessActor.User, userId, http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        if (await sessions.SessionIdAsync(http, userId) is not { } sessionId) return AuthJson.Unauthorized();

        // The body is optional: only a merge with an admin needs it.
        var code = http.Request.ContentLength is 0 ? null : (await AuthJson.ReadAsync<MergeRequest>(http))?.Code?.Trim();
        // SEC-09, SEC-15: guessing the admin's code is limited like a password, per user and per address.
        var address = http.Connection.RemoteIpAddress?.ToString() ?? "";
        if (!string.IsNullOrEmpty(code) && tries.Check($"merge-code:{userId}", address) is { } wait)
            return AuthJson.TooManyRequests(http, "rate_limited", wait, $"Too many wrong codes. Wait {AuthJson.Seconds(wait)} second(s).");
        // AUTH-68: the merged account's session keeps the proofs of this one (read before the merge may end this session).
        var proofs = await sessions.ProofsAsync(http, userId) ?? [];
        if (await merger.MergeAsync(sessionId, userId, code, http.RequestAborted) is not { } plan) return NoMerge();

        if (plan.Refusal is { } refusal)
        {
            if (refusal == "admin_code" && !string.IsNullOrEmpty(code)) log.LoginFailed("merge", $"wrong admin code from user {userId}");
            return Refused(refusal, plan.Field);
        }

        await users.AutoApproveAsync(plan.KeptId, http.RequestAborted);
        if (plan.KeptId != userId)
            await sessions.SignInAsync(http, plan.KeptId, http.User.FindFirstValue(SessionTokens.MethodClaim) ?? SessionTokens.ByDevLogin, proofs);
        return AuthJson.Ok(await users.ProfileAsync(plan.KeptId, http.RequestAborted));
    }

    private static async Task<IResult> DropAsync(HttpContext http, SessionTokens sessions, AccountMerger merger)
    {
        var userId = SessionTokens.UserId(http.User);
        if (await sessions.SessionIdAsync(http, userId) is not { } sessionId) return AuthJson.Unauthorized();
        await merger.DropAsync(sessionId, http.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>AUTH-30: an email code proves the address; a free address is added, one of another account makes a pending merge.</summary>
    private static async Task<IResult> LinkEmailAsync(
        HttpContext http, IDbContextFactory<IdentityDb> dbFactory, EmailCodes codes, SessionTokens sessions,
        AccountMerger merger, UserAdmin users, SecurityLog log, IAccessLog accessLog, TimeProvider time, EmailLinks links,
        IOptionsMonitor<IdentityOptions> options)
    {
        var request = await AuthJson.ReadAsync<EmailRequest>(http);
        if (EmailAddress.Normalize(request?.Email) is not { } email) return EmailLoginEndpoints.BadEmail();

        var userId = SessionTokens.UserId(http.User);
        // ADM-01: this door knows its caller.
        await accessLog.RecordAsync(AccessActor.User, userId, http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        if (await db.Users.AnyAsync(u => u.Id == userId && u.Email != null, http.RequestAborted))
            return AuthJson.Error(StatusCodes.Status409Conflict, "has_email", "This account has an email address already.");

        // AUTH-49: no code: the address is kept unproven and gets one link.
        if (string.IsNullOrWhiteSpace(request!.Code))
        {
            var wait = options.CurrentValue.EmailWaitSeconds;
            return await links.SendAsync(userId, email, http.Connection, http.RequestAborted) switch
            {
                EmailLinks.Sent.Ok => AuthJson.Ok(await users.ProfileAsync(userId, http.RequestAborted)),
                EmailLinks.Sent.TooSoon => AuthJson.TooManyRequests(http, "rate_limited", TimeSpan.FromSeconds(wait),
                    $"A link was sent a moment ago. Wait {wait} second(s)."),
                EmailLinks.Sent.TooMany => AuthJson.Error(StatusCodes.Status429TooManyRequests, "rate_limited",
                    "Too many links to this address today. Try again tomorrow."),
                _ => AuthJson.Error(StatusCodes.Status503ServiceUnavailable, "email_failed", "The email could not be sent. Try again later."),
            };
        }

        var (check, codeId) = await codes.CheckAsync(email, request.Code.Trim(), http.RequestAborted);
        if (check == CodeCheck.Wrong || !await codes.UseAsync(codeId, http.RequestAborted)) return SmsLoginEndpoints.WrongCode();

        return await ProvenAsync(http, db, sessions, merger, users, log, time, userId, email, request.NoMerge == true, byCode: true);
    }

    /// <summary>
    /// AUTH-30, AUTH-48: the user proved the address. A free one becomes the email; one of another account makes a
    /// pending merge, which needs a session of this user.
    /// </summary>
    private static async Task<IResult> ProvenAsync(
        HttpContext http, IdentityDb db, SessionTokens sessions, AccountMerger merger, UserAdmin users, SecurityLog log,
        TimeProvider time, long userId, string email, bool noMerge = false, bool byCode = false)
    {
        var signedIn = http.User.Identity?.IsAuthenticated == true && SessionTokens.UserId(http.User) == userId;
        if (await OwnerAsync(db, u => u.Email == email, http.RequestAborted) is { } other && other != userId)
        {
            if (noMerge) return ContactInUse("email address");
            return signedIn ? await OfferAsync(http, sessions, merger, userId, other, AccountMerger.ByEmail) : LogInToMerge();
        }
        try
        {
            await db.Users.Where(u => u.Id == userId && u.Email == null)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.Email, email).SetProperty(u => u.EmailVerifiedAt, time.GetUtcNow())
                    .SetProperty(u => u.UnverifiedEmail, (string?)null), http.RequestAborted);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Another account took the address in the same moment.
            if (await OwnerAsync(db, u => u.Email == email, http.RequestAborted) is { } owner)
            {
                if (noMerge) return ContactInUse("email address");
                return signedIn ? await OfferAsync(http, sessions, merger, userId, owner, AccountMerger.ByEmail) : LogInToMerge();
            }

            throw;
        }

        log.WayLinked(userId, AccountMerger.ByEmail);
        // AUTH-68: an email code given in this browser is an email proof of this session.
        if (byCode && signedIn) await sessions.AddProofAsync(http, userId, SessionTokens.ByEmail);
        return AuthJson.Ok(await users.ProfileAsync(userId, http.RequestAborted));
    }

    /// <summary>AUTH-60: inside an app's login a contact of another account is refused; nothing is merged (AUTH-31 stays apart).</summary>
    public static IResult ContactInUse(string what) => AuthJson.Error(StatusCodes.Status409Conflict, "contact_in_use",
        $"This {what} belongs to another Dalan account. Use another one; to merge the two accounts, use Login and security.");

    private static IResult LogInToMerge() => AuthJson.Error(StatusCodes.Status409Conflict, "log_in_to_merge",
        "This email belongs to another Dalan account. Log in to the account that asked for the link, then open the link again to merge.");

    /// <summary>
    /// AUTH-49: the link of the email proves it. No session is needed for a free address. A link opened without the
    /// session of its user, for an address of another account, is not spent, so it works again after a login.
    /// </summary>
    private static async Task<IResult> ProveByLinkAsync(
        HttpContext http, IDbContextFactory<IdentityDb> dbFactory, EmailLinks links, SessionTokens sessions,
        AccountMerger merger, UserAdmin users, SecurityLog log, IAccessLog accessLog, TimeProvider time)
    {
        var token = (await AuthJson.ReadAsync<LinkRequest>(http))?.Token;
        if (await links.FindAsync(token, http.RequestAborted) is not { } proven) return BadLink();

        // ADM-01: the link names its user, so this door knows its caller.
        await accessLog.RecordAsync(AccessActor.User, proven.UserId, http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var signedIn = http.User.Identity?.IsAuthenticated == true && SessionTokens.UserId(http.User) == proven.UserId;
        if (!signedIn && await OwnerAsync(db, u => u.Email == proven.Email, http.RequestAborted) is { } other && other != proven.UserId)
            return LogInToMerge();
        if (!await links.UseAsync(token!, http.RequestAborted)) return BadLink();
        return await ProvenAsync(http, db, sessions, merger, users, log, time, proven.UserId, proven.Email);
    }

    private static IResult BadLink() =>
        AuthJson.BadRequest("bad_link", "This link is used, too old or not right. Ask for a new one in the account screen.");


    /// <summary>AUTH-30: starts the GitHub login; its way back links instead of logging in (see the GitHub callback).</summary>
    private static async Task<IResult> LinkGitHubAsync(
        HttpContext http, IDbContextFactory<IdentityDb> dbFactory, SessionTokens sessions,
        IOptionsMonitor<IdentityOptions> options, TimeProvider time)
    {
        var github = options.CurrentValue.GitHub;
        if (!github.IsOn) return Results.NotFound();

        var userId = SessionTokens.UserId(http.User);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        if (await db.Users.AnyAsync(u => u.Id == userId && u.GithubId != null, http.RequestAborted))
            return Results.Redirect("/account?link_error=has_github");
        if (await sessions.SessionIdAsync(http, userId) is not { } sessionId) return AuthJson.Unauthorized();

        var state = GitHubLoginEndpoints.NewState();
        var expires = time.GetUtcNow().AddSeconds(github.StateSeconds);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.github_links (state_hash, session_id, expires_at)
            VALUES ({GitHubLoginEndpoints.StateHash(state)}, {sessionId}, {expires})
            """, http.RequestAborted);
        return GitHubLoginEndpoints.Authorize(http, github, state);
    }

    public static async Task<long?> OwnerAsync(
        IdentityDb db, System.Linq.Expressions.Expression<Func<User, bool>> match, CancellationToken cancellationToken) =>
        await db.Users.Where(match).Select(u => (long?)u.Id).FirstOrDefaultAsync(cancellationToken);

    private static string WayName(string way) => way switch
    {
        AccountMerger.ByPhone => "mobile number",
        AccountMerger.ByEmail => "email address",
        _ => "GitHub account",
    };

    private static IResult NoMerge() => AuthJson.Error(StatusCodes.Status404NotFound, "no_merge",
        "There is no merge waiting, or it ended. Prove the mobile number, email or GitHub account again.");

    private static IResult Refused(string refusal, string? field) => refusal switch
    {
        "merge_conflict" => AuthJson.Error(StatusCodes.Status409Conflict, "merge_conflict",
            $"Both accounts have a different {field}. An account has only one, so these accounts cannot be merged."),
        "admin" => AuthJson.Error(StatusCodes.Status403Forbidden, "admin_merge",
            "Both accounts are admins of Dalan. Two admin accounts cannot be merged."),
        "admin_code" => AuthJson.Error(StatusCodes.Status403Forbidden, "admin_merge",
            """One of these accounts is an admin of Dalan. Send the admin's code as {"code": "123456"}: the 6 digits """ +
            "the authenticator app shows now, or an unused recovery code. The admin's account is kept."),
        _ => AuthJson.Suspended(),
    };
}
