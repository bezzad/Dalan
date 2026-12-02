using System.Collections.Concurrent;
using Dalan.Sites.Contracts;
using Dalan.Sites.Data;
using Dalan.Sites.Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Login;

/// <summary>SITE-29: how a site asks its visitors to log in.</summary>
internal static class LoginMode
{
    public const string Off = "off";

    /// <summary>SITE-26: any Dalan user, through Dalan's login.</summary>
    public const string Dalan = "dalan";

    /// <summary>SITE-29: only the owner, with a passkey.</summary>
    public const string Passkey = "passkey";

    public static bool IsKnown(string? mode) => mode is Off or Dalan or Passkey;
}

/// <summary>The login of one site, in memory: its mode, its owner and, in mode passkey, its fresh paths (SITE-36).</summary>
internal sealed record SiteLogin(string Mode, long OwnerUserId, string[] FreshPaths);

internal sealed record SiteLoginRow(string Name, string Mode, long OwnerUserId, string[] FreshPaths);

/// <summary>
/// SITE-26, SITE-29: which sites ask for a login on the proxy, and which kind. Kept in the database and in memory, so the proxy
/// asks no database on each request. AUTH-40: Identity reads a site's owner, address and the Dalan login switch through
/// <see cref="ISiteDirectory"/>.
/// </summary>
internal sealed class SiteLogins(
    IDbContextFactory<SitesDb> dbFactory, IOptionsMonitor<SitesOptions> options, TimeProvider time, CustomDomains domains) : ISiteDirectory
{
    private readonly ConcurrentDictionary<string, SiteLogin> _on = new(StringComparer.Ordinal);

    /// <summary>SITE-26: the proxy asks for Dalan's login.</summary>
    public bool IsOn(string site) => _on.TryGetValue(site, out var login) && login.Mode == LoginMode.Dalan;

    /// <summary>The site's login, or null when it asks for none.</summary>
    public SiteLogin? Of(string site) => _on.GetValueOrDefault(site);

    public string ModeOf(string site) => _on.TryGetValue(site, out var login) ? login.Mode : LoginMode.Off;

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Database.SqlQuery<SiteLoginRow>($"""
            SELECT s.name, p.mode, s.owner_user_id, p.fresh_paths FROM sites.sites s JOIN sites.proxy_logins p ON p.site_id = s.id
            """).ToListAsync(cancellationToken);
        _on.Clear();
        foreach (var row in rows) _on[row.Name] = new SiteLogin(row.Mode, row.OwnerUserId, row.FreshPaths);
    }

    /// <summary>
    /// SITE-26, SITE-29: sets the mode of a site of the caller's (fresh paths only count in mode passkey). Null when the caller
    /// has no such site; else the site's name.
    /// </summary>
    public async Task<string?> SetAsync(long userId, long siteId, string mode, string[] freshPaths, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var site = await db.Sites.AsNoTracking().FirstOrDefaultAsync(s => s.Id == siteId && s.OwnerUserId == userId, cancellationToken);
        if (site is null) return null;
        if (mode == LoginMode.Off)
        {
            await db.Database.ExecuteSqlAsync($"DELETE FROM sites.proxy_logins WHERE site_id = {siteId}", cancellationToken);
            _on.TryRemove(site.Name, out _);
            return site.Name;
        }

        var fresh = mode == LoginMode.Passkey ? freshPaths : [];
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO sites.proxy_logins (site_id, created_at, mode, fresh_paths) VALUES ({siteId}, {time.GetUtcNow()}, {mode}, {fresh})
            ON CONFLICT (site_id) DO UPDATE SET mode = EXCLUDED.mode, fresh_paths = EXCLUDED.fresh_paths
            """, cancellationToken);
        _on[site.Name] = new SiteLogin(mode, userId, fresh);
        return site.Name;
    }

    /// <summary>
    /// SITE-26: "dalan http --login" turns the Dalan login on for these sites of the caller's. A site that already asks for a
    /// login (also a passkey) keeps it. Returns the names it was off for.
    /// </summary>
    public async Task<List<string>> TurnOnAsync(long userId, string[] names, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var turned = await db.Database.SqlQuery<string>($"""
            INSERT INTO sites.proxy_logins (site_id, created_at)
            SELECT s.id, {time.GetUtcNow()} FROM sites.sites s WHERE s.owner_user_id = {userId} AND s.name = ANY({names})
            ON CONFLICT DO NOTHING
            RETURNING (SELECT name FROM sites.sites WHERE id = site_id) AS "Value"
            """).ToListAsync(cancellationToken);
        foreach (var name in turned) _on[name] = new SiteLogin(LoginMode.Dalan, userId, []);
        return turned;
    }

    /// <summary>The site is gone; its row went with it in the database.</summary>
    public void Forget(string site) => _on.TryRemove(site, out _);

    public async Task<SiteLoginInfo?> FindAsync(string name, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        if (settings.Domain.Length == 0) return null;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var owner = await db.Sites.Where(s => s.Name == name).Select(s => (long?)s.OwnerUserId).FirstOrDefaultAsync(cancellationToken);
        return owner is null ? null : new SiteLoginInfo(owner.Value, settings.UrlOf(name), IsOn(name),
            ModeOf(name) == LoginMode.Passkey ? settings.PasskeyAddLoginMinutes : null,
            [.. domains.HostsOf(name).Select(host => $"{settings.Scheme}://{host}")]);
    }
}
