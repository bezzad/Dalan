using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Sites.Domains;
using Dalan.Sites.Login;
using Dalan.Sites.Names;
using Dalan.Sites.Passkeys;
using Dalan.Sites.Traffic;
using Dalan.Sites.Tunnel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.MySites;

internal sealed record ReserveRequest(string? Name);

/// <summary>SITE-26: <c>{"on":true}</c> is mode dalan; SITE-29: <see cref="Mode"/> "off", "dalan" or "passkey", with fresh paths (SITE-36).</summary>
internal sealed record LoginRequest(bool? On, string? Mode, string[]? Fresh);

/// <summary>
/// SITE-16; <see cref="Login"/>: SITE-26, the proxy asks for Dalan's login. <see cref="LoginMode"/> and <see cref="Fresh"/>: SITE-29,
/// SITE-36. <see cref="Locked"/>: SITE-62, the site is locked to one computer (only in the list).
/// </summary>
internal sealed record SiteJson(
    long Id, string Name, string Url, bool Online, DateTimeOffset CreatedAt, bool Login, string LoginMode, string[] Fresh, bool Locked = false)
{
    public static SiteJson Of(Site site, SitesOptions settings, TunnelHub hub, SiteLogins logins, bool locked = false) => new(
        site.Id, site.Name, settings.UrlOf(site.Name), hub.IsOnline(site.Name), site.CreatedAt, logins.IsOn(site.Name),
        logins.ModeOf(site.Name), logins.Of(site.Name)?.FreshPaths ?? [], locked);
}

/// <summary>SITE-27: the last requests of one site, oldest first.</summary>
internal sealed record TrafficJson(IEnumerable<TrafficEntry> Requests, bool Older);

/// <summary>The sites, and what the guide in "My apps" needs: the sites domain (empty: sites are off) and the agent's server.</summary>
internal sealed record MySitesJson(string Domain, string Scheme, string TunnelUrl, IEnumerable<SiteJson> Sites);

/// <summary>SITE-53: the asked names a site could take, in the order asked.</summary>
internal sealed record FreeNamesJson(string[] Free);

/// <summary>ADM-32: the user gets beta versions of the agent.</summary>
internal sealed record AgentChannelJson(bool Beta);

/// <summary>SITE-16: a builder's own sites, for "My apps".</summary>
internal static class MySitesEndpoints
{
    public static void MapMySites(this IEndpointRouteBuilder endpoints)
    {
        var sites = endpoints.MapGroup("/api/sites").RequireAuthorization(AccessKeys.SessionOrKeyPolicy)
            .AddEndpointFilter<BuilderOnly>();

        sites.MapGet("", async (HttpContext http, SiteBook book, TunnelHub hub, SiteLogins logins, ConsoleLocks locks, IOptionsMonitor<SitesOptions> options) =>
        {
            var settings = options.CurrentValue;
            var userId = TunnelEndpoints.UserId(http);
            var mine = await book.ListAsync(userId, http.RequestAborted);
            var locked = await locks.LockedSiteIdsAsync(userId, http.RequestAborted);
            return SitesJson.Ok(new MySitesJson(settings.Domain, settings.Scheme, settings.TunnelUrl,
                mine.Select(s => SiteJson.Of(s, settings, hub, logins, locked.Contains(s.Id)))));
        });

        // SITE-53: which of these names the user could take (the console guide suggests the first free one).
        sites.MapGet("/free", async (HttpContext http, SiteBook book, IOptionsMonitor<SitesOptions> options) =>
        {
            var asked = http.Request.Query["names"].ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (asked.Length > options.CurrentValue.MaxFreeNameChecks)
                return SitesJson.Error(StatusCodes.Status400BadRequest, "too_many_names", "Ask for fewer names at once.");
            return SitesJson.Ok(new FreeNamesJson(await book.FreeAsync(TunnelEndpoints.UserId(http), asked, http.RequestAborted)));
        });

        // ADM-32: "Receive beta versions of the agent" (CLI-159).
        sites.MapGet("/agent-channel", async (HttpContext http, Updates.AgentReports reports) =>
            SitesJson.Ok(new AgentChannelJson(await reports.IsBetaAsync(TunnelEndpoints.UserId(http), http.RequestAborted))));
        sites.MapPut("/agent-channel", async (HttpContext http, Updates.AgentReports reports) =>
        {
            if (await SitesJson.ReadAsync<AgentChannelJson>(http) is not { } asked)
                return SitesJson.Error(StatusCodes.Status400BadRequest, "bad_request", "Send {\"beta\": true} or {\"beta\": false}.");
            await reports.SetBetaAsync(TunnelEndpoints.UserId(http), asked.Beta, http.RequestAborted);
            return SitesJson.Ok(asked);
        });

        // SITE-26: the switch "Require login on the proxy"; SITE-29: or only the owner, with a passkey.
        sites.MapPut("/{siteId:long}/login", async (
            long siteId, HttpContext http, SiteBook book, TunnelHub hub, SiteLogins logins, IAuditLog audit, IOptionsMonitor<SitesOptions> options) =>
        {
            var userId = TunnelEndpoints.UserId(http);
            var asked = await SitesJson.ReadAsync<LoginRequest>(http);
            var mode = asked?.Mode ?? (asked?.On is { } on ? (on ? LoginMode.Dalan : LoginMode.Off) : null);
            var fresh = PasskeyGate.CleanFreshPaths(asked?.Fresh);
            if (!LoginMode.IsKnown(mode) || fresh is null)
                return SitesJson.Error(StatusCodes.Status400BadRequest, "bad_request",
                    "Send {\"mode\":\"off\"}, {\"mode\":\"dalan\"} or {\"mode\":\"passkey\",\"fresh\":[\"/admin\"]} (each fresh path starts with /, at most 20).");
            if (await logins.SetAsync(userId, siteId, mode!, fresh, http.RequestAborted) is not { } name)
                return SitesJson.Error(StatusCodes.Status404NotFound, "site_not_found", "You have no site with this id.");
            var site = (await book.ListAsync(userId, http.RequestAborted)).Single(s => s.Id == siteId);
            await audit.RecordAsync(userId, mode switch { LoginMode.Off => "site.login.off", LoginMode.Dalan => "site.login.on", _ => "site.login.passkey" }, $"site {name}",
                fresh.Length > 0 && mode == LoginMode.Passkey ? "fresh " + string.Join(',', fresh) : null, http.RequestAborted);
            return SitesJson.Ok(SiteJson.Of(site, options.CurrentValue, hub, logins));
        });

        // SITE-24: a name is kept before any agent runs; 200 when it is already the caller's.
        sites.MapPost("", async (
            HttpContext http, SiteBook book, TunnelHub hub, SiteLogins logins, IUserDirectory users, IOptionsMonitor<SitesOptions> options) =>
        {
            var settings = options.CurrentValue;
            if (settings.Domain.Length == 0)
                return SitesJson.Error(StatusCodes.Status503ServiceUnavailable, "sites_off", "Sites are not turned on in this server yet.");
            var name = (await SitesJson.ReadAsync<ReserveRequest>(http))?.Name;
            var userId = TunnelEndpoints.UserId(http);
            if (await TunnelEndpoints.SiteRefusedAsync(users, userId, http.RequestAborted) is { } refused) return refused;
            var before = await book.ListAsync(userId, http.RequestAborted);
            var (error, bad, claimed) = await book.ClaimAsync(userId, [name], http.RequestAborted);
            if (error != ClaimError.None) return TunnelEndpoints.ClaimFailed(error, bad, settings);
            var site = (await book.ListAsync(userId, http.RequestAborted)).Single(s => s.Name == claimed[0]);
            var json = SiteJson.Of(site, settings, hub, logins);
            return before.Any(s => s.Id == site.Id) ? SitesJson.Ok(json) : Results.Json(json, SitesJson.Options, statusCode: StatusCodes.Status201Created);
        });

        // SITE-27, SITE-45: the owner's own site only, one page at a time: `after` is the newest id the page has (live),
        // `before` the oldest (the next page back); never more than Sites:TrafficPageSize.
        sites.MapGet("/{siteId:long}/requests", async (long siteId, long? after, long? before, int? limit, HttpContext http, SiteBook book,
            SiteTraffic traffic, IOptionsMonitor<SitesOptions> options) =>
        {
            var site = (await book.ListAsync(TunnelEndpoints.UserId(http), http.RequestAborted)).FirstOrDefault(s => s.Id == siteId);
            if (site is null) return SitesJson.Error(StatusCodes.Status404NotFound, "site_not_found", "You have no site with this id.");
            var pageSize = Math.Max(1, options.CurrentValue.TrafficPageSize);
            var (requests, older) = traffic.Page(site.Name, after ?? 0, before, Math.Clamp(limit ?? pageSize, 1, pageSize));
            return SitesJson.Ok(new TrafficJson(requests, older));
        });

        sites.MapDelete("/{siteId:long}", async (long siteId, HttpContext http, SiteBook book, TunnelHub hub, SiteLogins logins, IUserDirectory users,
            SiteTraffic traffic, CustomDomains domains, DomainNotice notice) =>
        {
            var userId = TunnelEndpoints.UserId(http);
            var access = await users.GetAccessAsync(userId, http.RequestAborted);
            // SITE-51: its own domains go with it (the database removes their rows).
            var hosts = await domains.ListAsync(siteId, http.RequestAborted);
            // SEC-15: an admin deletes other users' sites only with the second factor on.
            if (await book.DeleteAsync(userId, access.ActsAsAdmin, siteId, http.RequestAborted) is not { } name)
                return SitesJson.Error(StatusCodes.Status404NotFound, "site_not_found", "You have no site with this id.");
            hub.Drop(name);
            logins.Forget(name);
            traffic.Forget(name);
            domains.ForgetSite(name);
            // The owner who deletes the site knows; when an admin did it, the owner hears of each domain.
            foreach (var host in hosts.Where(row => row.OwnerUserId != userId))
                await notice.SiteDeletedAsync(host, http.RequestAborted);
            return Results.NoContent();
        });
    }
}
