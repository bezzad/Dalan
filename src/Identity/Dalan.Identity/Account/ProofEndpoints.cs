using Dalan.Admin.Contracts;
using Dalan.Identity.Codes;
using Dalan.Identity.Data;
using Dalan.Identity.Sessions;
using Dalan.Identity.SmsLogin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Dalan.Identity.Account;

/// <summary>
/// AUTH-60: the step-up of an app's login. The code was sent to the account's own email or phone (the normal send doors, with
/// their proof of work and limits); here it becomes a proof of this browser's session of the same user (AUTH-68). It never
/// logs in another account, and a contact Dalan had kept unproven becomes proven by it (AUTH-48).
/// </summary>
internal static class ProofEndpoints
{
    private sealed record ProofRequest(string? Kind, string? Code);

    public static void MapProofs(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/account/proof", ProveAsync).RequireAuthorization();

    private static async Task<IResult> ProveAsync(
        HttpContext http, IDbContextFactory<IdentityDb> dbFactory, SmsCodes smsCodes, EmailCodes emailCodes, SessionTokens sessions,
        IAccessLog accessLog, TimeProvider time)
    {
        var request = await AuthJson.ReadAsync<ProofRequest>(http);
        var code = request?.Code?.Trim() ?? "";
        var phone = request?.Kind == "phone";
        if ((!phone && request?.Kind != "email") || code.Length == 0)
            return AuthJson.BadRequest("bad_request", """Send JSON like {"kind": "phone" or "email", "code": "123456"}.""");

        var userId = SessionTokens.UserId(http.User);
        // ADM-01: this door knows its caller.
        await accessLog.RecordAsync(AccessActor.User, userId, http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, http.RequestAborted);
        if (user is null) return AuthJson.Unauthorized();
        if ((phone ? user.Phone : user.Email) is not { } target)
            return AuthJson.Error(StatusCodes.Status409Conflict, "no_contact", phone
                ? "This account has no mobile number. Add one first."
                : "This account has no email address. Add one first.");

        var (check, codeId) = phone
            ? await smsCodes.CheckAsync(target, code, http.RequestAborted)
            : await emailCodes.CheckAsync(target, code, http.RequestAborted);
        var used = check == CodeCheck.Right && (phone
            ? await smsCodes.UseAsync(codeId, http.RequestAborted)
            : await emailCodes.UseAsync(codeId, http.RequestAborted));
        if (!used) return SmsLoginEndpoints.WrongCode();
        if (!await sessions.AddProofAsync(http, userId, phone ? SessionTokens.BySms : SessionTokens.ByEmail)) return AuthJson.Unauthorized();

        var now = time.GetUtcNow();
        if (phone && user.PhoneVerifiedAt is null)
            await db.Users.Where(u => u.Id == userId && u.Phone == target)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.PhoneVerifiedAt, now), http.RequestAborted);
        if (!phone && user.EmailVerifiedAt is null)
            await db.Users.Where(u => u.Id == userId && u.Email == target)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.EmailVerifiedAt, now), http.RequestAborted);
        return Results.NoContent();
    }
}
