using System.Collections.Concurrent;
using System.Security.Cryptography;
using Dalan.Relay.Contracts;
using Dalan.Sites.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Domains;

/// <summary>SITE-46: one own domain, with its site and the site's owner.</summary>
internal sealed record DomainRow(
    long Id, long SiteId, string SiteName, long OwnerUserId, string Host, string Zone, string Token, DateTimeOffset CreatedAt,
    DateTimeOffset? VerifiedAt, DateTimeOffset? LastCheckedAt, string? LastError, DateTimeOffset? StoppedAt)
{
    /// <summary>SITE-48: "active" (routed), "failed" (the recheck stopped it) or "waiting" (never active yet).</summary>
    public string State => VerifiedAt is not null ? DomainState.Active : StoppedAt is not null ? DomainState.Failed : DomainState.Waiting;
}

internal static class DomainState
{
    public const string Active = "active";
    public const string Failed = "failed";
    public const string Waiting = "waiting";
}

/// <summary>SITE-48: each part of a check. An error is null when its part passed.</summary>
internal sealed record DomainCheck(bool Txt, bool Points, bool Certificate, string? TxtError, string? PointsError)
{
    public bool Passed => Txt && Points;

    /// <summary>DNS did not answer: no part is a no.</summary>
    public bool Unknown => TxtError == DnsError || PointsError == DnsError;

    public string? Error => TxtError ?? PointsError;

    public const string DnsError = "dns_error";
}

internal enum AddError { None, Off, SiteNotFound, BadDomain, DalanDomain, Taken, Limit }

/// <summary>
/// SITE-46 to SITE-51: the own domains of sites, in the database and, for the active ones, in memory, so the proxy and the
/// certificate check ask no database on each request (SITE-49).
/// </summary>
internal sealed class CustomDomains(
    IDbContextFactory<SitesDb> dbFactory, IOptionsMonitor<SitesOptions> options, IConfiguration configuration, IFileViewHost view,
    IDomainLookup lookup, ICertificateProbe probe, TimeProvider time)
{
    /// <summary>Active host to site name.</summary>
    private readonly ConcurrentDictionary<string, string> _active = new(StringComparer.Ordinal);

    private const string Select = """
        SELECT d.id, d.site_id, s.name AS site_name, s.owner_user_id, d.host, d.zone, d.token, d.created_at, d.verified_at,
               d.last_checked_at, d.last_error, d.stopped_at
        FROM sites.domains d JOIN sites.sites s ON s.id = d.site_id
        """;

    /// <summary>SITE-49: the site of an active own domain, or null (also when own domains are off).</summary>
    public string? SiteOf(string host) =>
        options.CurrentValue.CustomDomainsEnabled && _active.TryGetValue(host.ToLowerInvariant(), out var site) ? site : null;

    /// <summary>AUTH-55: the active own domains of a site.</summary>
    public IReadOnlyList<string> HostsOf(string site) =>
        options.CurrentValue.CustomDomainsEnabled ? [.. _active.Where(pair => pair.Value == site).Select(pair => pair.Key).Order(StringComparer.Ordinal)] : [];

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Database.SqlQueryRaw<DomainRow>(Select + " WHERE d.verified_at IS NOT NULL").ToListAsync(cancellationToken);
        _active.Clear();
        foreach (var row in rows) _active[row.Host] = row.SiteName;
    }

    /// <summary>The site is gone; its rows went with it in the database.</summary>
    public void ForgetSite(string site)
    {
        foreach (var (host, name) in _active)
            if (name == site) _active.TryRemove(host, out _);
    }

    /// <summary>SITE-46: the own domains of one site of the owner's, or of every site for the admin (ADM-33).</summary>
    public async Task<List<DomainRow>> ListAsync(long? siteId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = siteId is { } id
            ? db.Database.SqlQueryRaw<DomainRow>(Select + " WHERE d.site_id = {0} ORDER BY d.id", id)
            : db.Database.SqlQueryRaw<DomainRow>(Select + " ORDER BY d.id");
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<DomainRow?> FindAsync(long domainId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQueryRaw<DomainRow>(Select + " WHERE d.id = {0}", domainId).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>SITE-47: Dalan's own hosts; they and every name under them are refused.</summary>
    public IEnumerable<string> DalanHosts()
    {
        var settings = options.CurrentValue;
        yield return DomainHost.HostOf(configuration["Admin:SiteUrl"]);
        yield return DomainHost.HostOf(configuration["Admin:BotApiUrl"]);
        yield return DomainHost.HostOf(settings.TunnelUrl);
        yield return DomainHost.HostOf(settings.Domain);
        yield return DomainHost.HostOf(settings.DemoHost);
        yield return DomainHost.HostOf(view.Host);
    }

    /// <summary>
    /// SITE-46 to SITE-48: adds a host to a site of the owner's and returns it with its token. The same host on the same site
    /// again returns the row it has.
    /// </summary>
    public async Task<(AddError Error, DomainRow? Row, bool Made)> AddAsync(long ownerUserId, long siteId, string? text, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        if (!settings.CustomDomainsEnabled) return (AddError.Off, null, false);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.Sites.AnyAsync(s => s.Id == siteId && s.OwnerUserId == ownerUserId, cancellationToken)) return (AddError.SiteNotFound, null, false);
        var (host, error) = DomainHost.Normalize(text, DalanHosts());
        if (host is null) return (error == "dalan_domain" ? AddError.DalanDomain : AddError.BadDomain, null, false);

        var existing = await db.Database.SqlQueryRaw<DomainRow>(Select + " WHERE d.host = {0}", host).FirstOrDefaultAsync(cancellationToken);
        if (existing is not null) return existing.SiteId == siteId ? (AddError.None, existing, false) : (AddError.Taken, null, false);

        // Decision 3: a host with its own SOA is a main domain; its CNAME goes on "@" (CNAME flattening, m155).
        var zone = await lookup.ZoneAsync(host, cancellationToken) ?? DomainHost.GuessZone(host);

        var token = "dalan-" + Base32(RandomNumberGenerator.GetBytes(20));
        var made = await db.Database.SqlQuery<long>($"""
            INSERT INTO sites.domains (site_id, host, zone, token, created_at)
            SELECT {siteId}, {host}, {zone}, {token}, {time.GetUtcNow()}
            WHERE (SELECT count(*) FROM sites.domains WHERE site_id = {siteId}) < {settings.CustomDomainsPerSite}
            ON CONFLICT (host) DO NOTHING
            RETURNING id AS "Value"
            """).ToListAsync(cancellationToken);
        if (made.Count == 1) return (AddError.None, await FindAsync(made[0], cancellationToken), true);
        // Either the limit, or another site took the host a moment ago.
        var taken = await db.Database.SqlQueryRaw<DomainRow>(Select + " WHERE d.host = {0}", host).FirstOrDefaultAsync(cancellationToken);
        return taken is null ? (AddError.Limit, null, false) : taken.SiteId == siteId ? (AddError.None, taken, false) : (AddError.Taken, null, false);
    }

    /// <summary>
    /// SITE-48, SITE-51: asks DNS and stores the answer. Both records right: active (and in the proxy); a definite no stops an
    /// active host; a DNS error stores nothing. The certificate is asked only when <paramref name="certificate"/> and the
    /// records are right. Returns the check, the row after it, and true when it became active now.
    /// </summary>
    public async Task<(DomainCheck Check, DomainRow Row, bool Verified, bool Stopped)> CheckAsync(
        DomainRow row, bool certificate, CancellationToken cancellationToken)
    {
        var check = await AskAsync(row, cancellationToken);
        if (check.Unknown) return (check, row, false, false);

        var now = time.GetUtcNow();
        var verified = check.Passed && row.VerifiedAt is null;
        var stopped = !check.Passed && row.VerifiedAt is not null;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            if (check.Passed)
            {
                await db.Database.ExecuteSqlAsync($"""
                    UPDATE sites.domains SET last_checked_at = {now}, last_error = NULL, stopped_at = NULL,
                        verified_at = coalesce(verified_at, {now})
                    WHERE id = {row.Id}
                    """, cancellationToken);
                _active[row.Host] = row.SiteName;
            }
            else
            {
                await db.Database.ExecuteSqlAsync($"""
                    UPDATE sites.domains SET last_checked_at = {now}, last_error = {check.Error}, verified_at = NULL,
                        stopped_at = CASE WHEN verified_at IS NOT NULL THEN {now} ELSE stopped_at END
                    WHERE id = {row.Id}
                    """, cancellationToken);
                _active.TryRemove(row.Host, out _);
            }
        }

        var after = await FindAsync(row.Id, cancellationToken) ?? row;
        if (certificate && check.Passed) check = check with { Certificate = await probe.ReadyAsync(row.Host, cancellationToken) };
        return (check, after, verified, stopped);
    }

    /// <summary>SITE-46, ADM-33: removes a host; it leaves the proxy at once.</summary>
    public async Task RemoveAsync(DomainRow row, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"DELETE FROM sites.domains WHERE id = {row.Id}", cancellationToken);
        _active.TryRemove(row.Host, out _);
    }

    /// <summary>SITE-51: the active hosts not checked for <see cref="SitesOptions.CustomDomainRecheckHours"/>.</summary>
    public async Task<List<DomainRow>> DueAsync(CancellationToken cancellationToken)
    {
        var before = time.GetUtcNow().AddHours(-options.CurrentValue.CustomDomainRecheckHours);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Database.SqlQueryRaw<DomainRow>(
            Select + " WHERE d.verified_at IS NOT NULL AND coalesce(d.last_checked_at, d.verified_at) <= {0} ORDER BY d.id", before)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// SITE-48: the TXT, then the pointer: a CNAME to the site's own name, or (CNAME flattening, no CNAME seen) only addresses
    /// the site's own name has now. No address is kept in settings, so a move of the server needs nothing from builders (m155).
    /// </summary>
    private async Task<DomainCheck> AskAsync(DomainRow row, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        var texts = await lookup.TxtAsync(DomainHost.TxtName(row.Host), cancellationToken);
        var txtError = texts is null ? DomainCheck.DnsError
            : texts.Contains(row.Token, StringComparer.Ordinal) ? null
            : texts.Count > 0 ? "txt_wrong" : "txt_missing";

        var records = await lookup.AddressAsync(row.Host, cancellationToken);
        var sites = DomainHost.HostOf(settings.Domain);
        var own = $"{row.SiteName}.{sites}";
        string? pointsError;
        if (records is null) pointsError = DomainCheck.DnsError;
        else
        {
            var cnames = records.Cnames.Select(name => name.TrimEnd('.').ToLowerInvariant()).ToList();
            if (cnames.Contains(own)) pointsError = null;
            else if (cnames.Any(name => name == sites || name.EndsWith("." + sites, StringComparison.Ordinal))) pointsError = "points_other_site";
            else if (records.Addresses.Count == 0) pointsError = cnames.Count == 0 ? "points_missing" : "points_elsewhere";
            else if (cnames.Count > 0) pointsError = "points_elsewhere";
            else
            {
                var ours = await lookup.AddressAsync(own, cancellationToken);
                pointsError = ours is null ? DomainCheck.DnsError
                    : ours.Addresses.Count > 0 && records.Addresses.All(ours.Addresses.Contains) ? null : "points_elsewhere";
            }
        }

        return new DomainCheck(txtError is null, pointsError is null, false, txtError, pointsError);
    }

    /// <summary>RFC 4648 base32 in lower case, no padding: letters and digits a DNS panel takes as they are.</summary>
    private static string Base32(byte[] bytes)
    {
        const string alphabet = "abcdefghijklmnopqrstuvwxyz234567";
        var text = new System.Text.StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in bytes)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                text.Append(alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }

        if (bits > 0) text.Append(alphabet[(buffer << (5 - bits)) & 31]);
        return text.ToString();
    }
}

/// <summary>SITE-48: at most <see cref="SitesOptions.CustomDomainChecksPerMinute"/> checks per user in each minute, in memory.</summary>
internal sealed class DomainCheckLimit(IOptionsMonitor<SitesOptions> options, TimeProvider time)
{
    private readonly ConcurrentDictionary<long, (long Minute, int Calls)> _calls = new();
    private long _swept;

    public bool TryEnter(long userId)
    {
        var minute = time.GetUtcNow().ToUnixTimeSeconds() / 60;
        if (Interlocked.Exchange(ref _swept, minute) != minute)
            foreach (var (old, value) in _calls)
                if (value.Minute != minute) _calls.TryRemove(old, out _);
        var now = _calls.AddOrUpdate(userId, (minute, 1), (_, old) => old.Minute == minute ? (minute, old.Calls + 1) : (minute, 1));
        return now.Calls <= options.CurrentValue.CustomDomainChecksPerMinute;
    }
}
