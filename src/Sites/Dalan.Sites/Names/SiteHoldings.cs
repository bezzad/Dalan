using Dalan.Identity.Contracts;
using Dalan.Sites.Data;
using Dalan.Sites.Login;
using Dalan.Sites.Passkeys;
using Microsoft.EntityFrameworkCore;

namespace Dalan.Sites.Names;

/// <summary>
/// AUTH-32: a user's sites and live demos are products, so an account that has them is the one a merge keeps.
/// AUTH-46: after a merge they belong to the kept account.
/// </summary>
internal sealed class SiteHoldings(IDbContextFactory<SitesDb> dbFactory, TimeProvider time, PasskeyStore passkeys, SiteLogins logins) : IUserHoldings, IUserMergeListener
{
    public async Task<UserHoldings> CountAsync(long userId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var sites = await db.Sites.CountAsync(s => s.OwnerUserId == userId, cancellationToken);
        var demos = await db.Demos.CountAsync(d => d.OwnerUserId == userId && d.EndedAt == null && d.ExpiresAt > now, cancellationToken);
        return new UserHoldings(Sites: sites + demos);
    }

    /// <summary>
    /// AUTH-46: sites and demos change owner, names and ids stay. Safe to run twice. A live tunnel of the gone account
    /// gets session_ended on its next call (SITE-04) and opens again with its access key, which moved too.
    /// </summary>
    public async Task UserMergedAsync(long fromUserId, long intoUserId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Sites.Where(s => s.OwnerUserId == fromUserId)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.OwnerUserId, intoUserId), cancellationToken);
        // SITE-25: the kept account's admins heard of these names already.
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO sites.site_notices (owner_user_id, name)
            SELECT {intoUserId}, name FROM sites.site_notices WHERE owner_user_id = {fromUserId}
            ON CONFLICT DO NOTHING
            """, cancellationToken);
        await PasskeyStore.UserMergedAsync(db, fromUserId, intoUserId, cancellationToken);
        await db.Demos.Where(d => d.OwnerUserId == fromUserId)
            .ExecuteUpdateAsync(set => set.SetProperty(d => d.OwnerUserId, intoUserId), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        // SITE-29, SITE-33: the owner in memory changes with them.
        await logins.LoadAsync(cancellationToken);
        await passkeys.LoadAsync(cancellationToken);
    }
}
