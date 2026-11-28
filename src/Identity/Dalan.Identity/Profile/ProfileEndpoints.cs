using Dalan.Identity.Data;
using Dalan.Identity.Sessions;
using Dalan.Identity.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.Profile;

/// <summary>AUTH-47: first name, last name and national id of the own account.</summary>
internal static class ProfileEndpoints
{
    private sealed record ProfileRequest(string? FirstName, string? LastName, string? NationalId);

    public static void MapProfile(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPut("/api/account/profile", SaveAsync).RequireAuthorization();

    private static async Task<IResult> SaveAsync(
        HttpContext http, IDbContextFactory<IdentityDb> dbFactory, UserAdmin users, IOptionsMonitor<IdentityOptions> options)
    {
        var request = await AuthJson.ReadAsync<ProfileRequest>(http);
        if (request is null)
            return AuthJson.BadRequest("bad_request", """Send JSON like {"first_name": "Sara", "last_name": "Rezaei", "national_id": "0012345672"}.""");

        var max = options.CurrentValue.MaxPersonNameLength;
        var first = Clean(request.FirstName);
        var last = Clean(request.LastName);
        if (first?.Length > max || last?.Length > max)
            return AuthJson.BadRequest("bad_person_name", $"A first or last name has at most {max} characters.");
        var nationalId = string.IsNullOrWhiteSpace(request.NationalId) ? null : NationalId.Normalize(request.NationalId);
        if (nationalId is null && !string.IsNullOrWhiteSpace(request.NationalId))
            return AuthJson.BadRequest("bad_national_id", "A national id has 10 digits, and its last digit must be right.");

        var userId = SessionTokens.UserId(http.User);
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, http.RequestAborted);
        if (user is null) return AuthJson.Unauthorized();

        // AUTH-50: a new national id is checked again.
        if (user.NationalId != nationalId) user.NationalIdCheck = null;
        (user.FirstName, user.LastName, user.NationalId) = (first, last, nationalId);
        await db.SaveChangesAsync(http.RequestAborted);
        return AuthJson.Ok(await users.ProfileAsync(userId, http.RequestAborted));
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>AUTH-50: the built-in check, until a provider plugin replaces it. It says "match" for all.</summary>
internal sealed class NoIdentityCheck : Contracts.IIdentityCheck
{
    public Task<Contracts.IdentityMatch> CheckAsync(string nationalId, string phone, CancellationToken cancellationToken) =>
        Task.FromResult(Contracts.IdentityMatch.Match);
}
