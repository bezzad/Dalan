using System.Globalization;
using Dalan.Identity.Contracts;
using Dalan.Identity.Data;
using Dalan.Identity.SecondFactor;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.Users;

/// <summary>ADM-11 and AUTH-18 to AUTH-20: what the admin door and the builder area ask of Identity.</summary>
internal sealed class UserAdmin(
    IDbContextFactory<IdentityDb> dbFactory,
    SuspendedUsers suspendedUsers,
    IIdentityCheck identityCheck,
    IOptionsMonitor<IdentityOptions> options,
    TimeProvider time) : IUserAdmin
{
    /// <summary>AUTH-18: read on every call, so a change of the setting works at once.</summary>
    public bool IsAdminPhone(string? phone) => phone is not null && AdminPhones().Contains(phone);

    /// <summary>The numbers of Identity:AdminPhones as +989121234567.</summary>
    public List<string> AdminPhones() => [.. (options.CurrentValue.AdminPhones ?? "")
        .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(PhoneNumber.Normalize)
        .OfType<string>()];

    public async Task<UserAccess> GetAccessAsync(long userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Phone, u.Builder, u.SuspendedAt, u.NationalId, u.NationalIdCheck })
            .FirstOrDefaultAsync(cancellationToken);
        if (user is null || user.SuspendedAt is not null) return new UserAccess(false, false, user is not null);

        var isAdmin = IsAdminPhone(user.Phone);
        return new UserAccess(isAdmin, isAdmin || user.Builder == BuilderState.Approved, false)
        {
            // SEC-15: the admin door asks it on every call.
            HasSecondFactor = isAdmin && await SecondFactors.IsOnAsync(db, userId, cancellationToken),
            SiteRefusal = isAdmin ? null
                : user.Phone is null ? "phone_required"
                : !options.CurrentValue.NationalIdCheck ? null
                : user.NationalId is null ? "national_id_required"
                : await NationalIdCheckAsync(db, userId, user.NationalId, user.Phone, user.NationalIdCheck, cancellationToken),
        };
    }

    /// <summary>
    /// AUTH-50: the kept answer for this phone and id, or a new one. A match or no match is kept (a change of the phone
    /// or the id clears it); "unknown" is not, so the next call asks again.
    /// </summary>
    private async Task<string?> NationalIdCheckAsync(
        IdentityDb db, long userId, string nationalId, string phone, string? kept, CancellationToken cancellationToken)
    {
        if (kept is null)
        {
            var answer = await identityCheck.CheckAsync(nationalId, phone, cancellationToken);
            if (answer == IdentityMatch.Unknown) return "national_id_unknown";
            kept = answer == IdentityMatch.Match ? "match" : "no_match";
            var now = time.GetUtcNow();
            await db.Users.Where(u => u.Id == userId && u.NationalId == nationalId && u.Phone == phone)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.NationalIdCheck, kept).SetProperty(u => u.NationalIdCheckedAt, now),
                    cancellationToken);
        }

        return kept == "match" ? null : "national_id_mismatch";
    }

    public async Task<IReadOnlyList<AdminUser>> SearchAsync(
        string query, long? before, int limit, CancellationToken cancellationToken)
    {
        var text = query.Trim();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var users = db.Users.Where(u => before == null || u.Id < before);
        if (text.Length > 0)
        {
            var phone = PhoneNumber.Normalize(text.Replace(" ", "", StringComparison.Ordinal));
            var email = EmailAddress.Normalize(text);
            var id = long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
#pragma warning disable CA1308 // Usernames are compared in lower case, as the unique index does (AUTH-01).
            var lower = text.ToLowerInvariant();
#pragma warning restore CA1308
#pragma warning disable CA1304, CA1311, CA1862 // Runs in PostgreSQL.
            users = users.Where(u => u.Id == id || (phone != null && u.Phone == phone) || (email != null && u.Email == email)
                || (u.Username != null && u.Username.ToLower() == lower)
                || u.DisplayName.StartsWith(text));
#pragma warning restore CA1304, CA1311, CA1862
        }

        return await Shape(db, users.OrderByDescending(u => u.Id).Take(limit)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminUser>> BuilderRequestsAsync(int limit, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Shape(db, db.Users
                .Where(u => u.Builder == BuilderState.Requested)
                .OrderBy(u => u.BuilderRequestedAt).ThenBy(u => u.Id)
                .Take(limit))
            .ToListAsync(cancellationToken);
    }

    public async Task<AdminUser?> SetBuilderAsync(long userId, bool approve, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var changed = await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(u => u.Builder, approve ? BuilderState.Approved : BuilderState.Refused)
                .SetProperty(u => u.BuilderRequestedAt, (DateTimeOffset?)null), cancellationToken);
        return changed == 0 ? null : await FindAsync(db, userId, cancellationToken);
    }

    public async Task<AdminUser?> SetSuspendedAsync(long userId, bool suspended, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var at = suspended ? time.GetUtcNow() : (DateTimeOffset?)null;
        var changed = await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.SuspendedAt, u => suspended ? u.SuspendedAt ?? at : null), cancellationToken);
        if (changed == 0) return null;

        // First the memory, so the session token stops before the call returns; then every device's refresh token.
        suspendedUsers.Set(userId, suspended);
        if (suspended)
        {
            await db.Sessions.Where(s => s.UserId == userId).ExecuteDeleteAsync(cancellationToken);
            // AUTH-63: every Login with Dalan token of the account ends too, so a lifted suspension brings none back.
            await OAuth.OAuthStore.EndUserTokensAsync(db, userId, cancellationToken);
        }
        return await FindAsync(db, userId, cancellationToken);
    }

    /// <summary>AUTH-04, AUTH-18, AUTH-19: what the user may see of the own account.</summary>
    public async Task<ProfileJson?> ProfileAsync(long userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        return user is null ? null : new ProfileJson(
            user.Id, user.DisplayName, user.Username, user.Email, user.PasswordHash != null, user.Phone != null,
            IsAdminPhone(user.Phone), BuilderName(user.Builder), user.GithubId != null,
            await SecondFactors.IsOnAsync(db, userId, cancellationToken))
        {
            UnverifiedPhone = user.UnverifiedPhone,
            UnverifiedEmail = user.UnverifiedEmail,
            FirstName = user.FirstName,
            LastName = user.LastName,
            NationalId = user.NationalId,
        };
    }

    /// <summary>
    /// AUTH-39: with Identity:AutoBuilder on, every user becomes a builder with no request: bots need no phone.
    /// Only "refused" (by an admin) stays.
    /// </summary>
    public async Task AutoApproveAsync(long userId, CancellationToken cancellationToken)
    {
        if (!options.CurrentValue.AutoBuilder) return;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Users.Where(u => u.Id == userId
                && (u.Builder == BuilderState.None || u.Builder == BuilderState.Requested))
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.Builder, BuilderState.Approved), cancellationToken);
    }

    private static string BuilderName(BuilderState state) => state switch
    {
        BuilderState.Requested => "requested",
        BuilderState.Approved => "approved",
        BuilderState.Refused => "refused",
        _ => "none",
    };

    public async Task<UserCounts> CountAsync(DateTimeOffset newSince, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return new UserCounts(
            await db.Users.CountAsync(cancellationToken),
            await db.Users.CountAsync(u => u.CreatedAt >= newSince, cancellationToken),
            await db.Users.CountAsync(u => u.Builder == BuilderState.Requested, cancellationToken));
    }

    public async Task<IReadOnlyDictionary<DateOnly, int>> CreatedPerDayAsync(DateTimeOffset since, string timeZone, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Users.Where(u => u.CreatedAt >= since)
            .GroupBy(u => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(u.CreatedAt.UtcDateTime, timeZone).Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => DateOnly.FromDateTime(g.Day), g => g.Count, cancellationToken);
    }

    public async Task<IReadOnlyList<NewUser>> JoinedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Users.AsNoTracking().Where(u => u.CreatedAt >= since)
            .Select(u => new NewUser(u.Id, u.Phone != null, u.CreatedAt)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminUser>> FindAsync(IReadOnlyCollection<long> userIds, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Shape(db, db.Users.Where(u => userIds.Contains(u.Id)).OrderByDescending(u => u.Id)).ToListAsync(cancellationToken);
    }

    public async Task<string?> VerifiedEmailAsync(long userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Users.Where(u => u.Id == userId && u.EmailVerifiedAt != null)
            .Select(u => u.Email).FirstOrDefaultAsync(cancellationToken);
    }

    public string? NormalizePhone(string? input) => PhoneNumber.Normalize(input?.Replace(" ", "", StringComparison.Ordinal));

    public string? NormalizeEmail(string? input) => EmailAddress.Normalize(input);

    public async Task<AdminUser?> FindAsync(long userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await FindAsync(db, userId, cancellationToken);
    }

    private static Task<AdminUser?> FindAsync(IdentityDb db, long userId, CancellationToken cancellationToken) =>
        Shape(db, db.Users.Where(u => u.Id == userId)).FirstOrDefaultAsync(cancellationToken);

    private static IQueryable<AdminUser> Shape(IdentityDb db, IQueryable<User> users) => users.AsNoTracking().Select(u => new AdminUser(
        u.Id, u.Phone, u.Email, u.DisplayName, u.Username, u.CreatedAt, u.Builder, u.BuilderRequestedAt, u.SuspendedAt != null,
        db.Sessions.Where(s => s.UserId == u.Id).Max(s => (DateTimeOffset?)s.RotatedAt)));
}
