using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Sites.Names;
using Dalan.Sites.Tunnel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Domains;

internal sealed record AddDomainRequest(string? Host);

/// <summary>SITE-47: one record to add in the DNS panel: its type, its name there ("@", "www", "_dalan.www"), its full name and value.</summary>
internal sealed record DomainRecordJson(string Type, string Name, string FullName, string Value);

/// <summary>SITE-45, SITE-47: an own domain for its owner (and for the admin, ADM-33).</summary>
internal sealed record DomainJson(
    long Id, string Host, string Site, long OwnerUserId, string State, string? Error, string Url, DateTimeOffset CreatedAt,
    DateTimeOffset? VerifiedAt, DateTimeOffset? LastCheckedAt, DomainRecordJson[] Records)
{
    public static DomainJson Of(DomainRow row, SitesOptions settings)
    {
        var apex = row.Host == row.Zone;
        var pointer = apex
            ? new DomainRecordJson("A", "@", row.Host, settings.PublicIPv4)
            : new DomainRecordJson("CNAME", DomainHost.Relative(row.Host, row.Zone), row.Host, $"{row.SiteName}.{DomainHost.HostOf(settings.Domain)}");
        var txt = new DomainRecordJson("TXT", DomainHost.Relative(DomainHost.TxtName(row.Host), row.Zone), DomainHost.TxtName(row.Host), row.Token);
        return new DomainJson(row.Id, row.Host, row.SiteName, row.OwnerUserId, row.State, row.LastError, $"{settings.Scheme}://{row.Host}",
            row.CreatedAt, row.VerifiedAt, row.LastCheckedAt, [pointer, txt]);
    }
}

/// <summary>
/// SITE-45: the own domains of one site, what "My domain" needs: on or off, the limit, the address a CNAME points to, and
/// whether a main domain can be added (<see cref="SitesOptions.PublicIPv4"/> is set).
/// </summary>
internal sealed record DomainsJson(bool Enabled, int Limit, string Target, bool MainDomains, IEnumerable<DomainJson> Domains);

/// <summary>SITE-47: the answer of Check: each part on its own.</summary>
internal sealed record CheckJson(DomainJson Domain, bool Txt, bool Points, bool Certificate, string? TxtError, string? PointsError);

/// <summary>ADM-33: every own domain.</summary>
internal sealed record AdminDomainsJson(IEnumerable<DomainJson> Domains);

/// <summary>SITE-45 to SITE-47: "My domain" of a site (its owner only), and ADM-33 for the admin.</summary>
internal static class DomainEndpoints
{
    public static void MapDomains(this IEndpointRouteBuilder endpoints)
    {
        var domains = endpoints.MapGroup("/api/sites/{siteId:long}/domains").RequireAuthorization(AccessKeys.SessionOrKeyPolicy)
            .AddEndpointFilter<BuilderOnly>();

        domains.MapGet("", async (long siteId, HttpContext http, SiteBook book, CustomDomains store, IOptionsMonitor<SitesOptions> options) =>
        {
            if (await SiteAsync(http, book, siteId) is not { } site) return SiteNotFound();
            var settings = options.CurrentValue;
            var rows = await store.ListAsync(site.Id, http.RequestAborted);
            return SitesJson.Ok(new DomainsJson(settings.CustomDomainsEnabled, settings.CustomDomainsPerSite,
                $"{site.Name}.{DomainHost.HostOf(settings.Domain)}", settings.PublicIPv4.Length > 0, rows.Select(row => DomainJson.Of(row, settings))));
        });

        domains.MapPost("", async (long siteId, HttpContext http, CustomDomains store, IAuditLog audit, IOptionsMonitor<SitesOptions> options) =>
        {
            var settings = options.CurrentValue;
            var userId = TunnelEndpoints.UserId(http);
            var asked = (await SitesJson.ReadAsync<AddDomainRequest>(http))?.Host;
            var (error, row, made) = await store.AddAsync(userId, siteId, asked, http.RequestAborted);
            if (error != AddError.None) return AddFailed(error, settings);
            var domain = row!;
            if (!made) return SitesJson.Ok(DomainJson.Of(domain, settings));
            await audit.RecordAsync(userId, "site.domain.add", $"site {domain.SiteName}", domain.Host, http.RequestAborted);
            return Results.Json(DomainJson.Of(domain, settings), SitesJson.Options, statusCode: StatusCodes.Status201Created);
        });

        domains.MapPost("/{domainId:long}/check", async (
            long siteId, long domainId, HttpContext http, SiteBook book, CustomDomains store, DomainCheckLimit limit, IAuditLog audit,
            IOptionsMonitor<SitesOptions> options) =>
        {
            var settings = options.CurrentValue;
            var userId = TunnelEndpoints.UserId(http);
            if (await SiteAsync(http, book, siteId) is null || await store.FindAsync(domainId, http.RequestAborted) is not { } row || row.SiteId != siteId)
                return DomainNotFound();
            if (!settings.CustomDomainsEnabled) return Off();
            if (!limit.TryEnter(userId))
                return SitesJson.Error(StatusCodes.Status429TooManyRequests, "too_many_checks",
                    $"At most {settings.CustomDomainChecksPerMinute} checks a minute. Wait a moment and check again.");
            var (check, after, verified, stopped) = await store.CheckAsync(row, certificate: true, http.RequestAborted);
            if (verified) await audit.RecordAsync(userId, "site.domain.verify", $"site {row.SiteName}", row.Host, http.RequestAborted);
            if (stopped) await audit.RecordAsync(userId, "site.domain.stop", $"site {row.SiteName}", $"{row.Host} {check.Error}", http.RequestAborted);
            return SitesJson.Ok(new CheckJson(DomainJson.Of(after, settings), check.Txt, check.Points, check.Certificate, check.TxtError, check.PointsError));
        });

        domains.MapDelete("/{domainId:long}", async (
            long siteId, long domainId, HttpContext http, SiteBook book, CustomDomains store, IAuditLog audit) =>
        {
            if (await SiteAsync(http, book, siteId) is null || await store.FindAsync(domainId, http.RequestAborted) is not { } row || row.SiteId != siteId)
                return DomainNotFound();
            await store.RemoveAsync(row, http.RequestAborted);
            await audit.RecordAsync(TunnelEndpoints.UserId(http), "site.domain.remove", $"site {row.SiteName}", row.Host, http.RequestAborted);
            return Results.NoContent();
        });

        // ADM-33: every own domain for the admin, with the second factor (SEC-15).
        var admin = endpoints.MapGroup("/api/admin/domains").RequireAuthorization().AddEndpointFilter<AdminOnly>();
        admin.MapGet("", async (HttpContext http, CustomDomains store, IOptionsMonitor<SitesOptions> options) =>
            SitesJson.Ok(new AdminDomainsJson((await store.ListAsync(null, http.RequestAborted)).Select(row => DomainJson.Of(row, options.CurrentValue)))));
        admin.MapDelete("/{domainId:long}", async (long domainId, HttpContext http, CustomDomains store, IAuditLog audit) =>
        {
            if (await store.FindAsync(domainId, http.RequestAborted) is not { } row) return DomainNotFound();
            await store.RemoveAsync(row, http.RequestAborted);
            await audit.RecordAsync(TunnelEndpoints.UserId(http), "site.domain.remove", $"site {row.SiteName}", $"{row.Host} admin", http.RequestAborted);
            return Results.NoContent();
        });
    }

    private static async Task<Site?> SiteAsync(HttpContext http, SiteBook book, long siteId) =>
        (await book.ListAsync(TunnelEndpoints.UserId(http), http.RequestAborted)).FirstOrDefault(s => s.Id == siteId);

    private static IResult SiteNotFound() => SitesJson.Error(StatusCodes.Status404NotFound, "site_not_found", "You have no site with this id.");

    private static IResult DomainNotFound() =>
        SitesJson.Error(StatusCodes.Status404NotFound, "domain_not_found", "This site has no such domain. Load the list again.");

    private static IResult Off() =>
        SitesJson.Error(StatusCodes.Status503ServiceUnavailable, "domains_off", "Own domains are turned off on this server.");

    private static IResult AddFailed(AddError error, SitesOptions settings) => error switch
    {
        AddError.Off => Off(),
        AddError.SiteNotFound => SiteNotFound(),
        AddError.BadDomain => SitesJson.Error(StatusCodes.Status400BadRequest, "bad_domain",
            "Write a domain like example.ir or www.example.ir, with no http:// and no path."),
        AddError.DalanDomain => SitesJson.Error(StatusCodes.Status400BadRequest, "dalan_domain",
            "This is one of Dalan's own domains. Use a domain of your own."),
        AddError.ApexNotSupported => SitesJson.Error(StatusCodes.Status400BadRequest, "apex_not_supported",
            "A main domain cannot point to Dalan on this server yet. Add a subdomain like www.example.ir."),
        AddError.Taken => SitesJson.Error(StatusCodes.Status409Conflict, "domain_taken",
            "This domain belongs to another site on Dalan. Remove it there first."),
        _ => SitesJson.Error(StatusCodes.Status409Conflict, "domain_limit",
            $"A site may have at most {settings.CustomDomainsPerSite} own domains. Remove one first."),
    };
}

/// <summary>ADM-33: only an admin with the second factor (SEC-15); every call is in the access log (rule 13).</summary>
internal sealed class AdminOnly(IUserDirectory users, IAccessLog accessLog) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var userId = TunnelEndpoints.UserId(http);
        await accessLog.RecordAsync(AccessActor.User, userId, http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        var access = await users.GetAccessAsync(userId, http.RequestAborted);
        if (!access.IsAdmin) return SitesJson.Error(StatusCodes.Status403Forbidden, "not_admin", "Only an admin of Dalan may do this.");
        return access.HasSecondFactor
            ? await next(context)
            : SitesJson.Error(StatusCodes.Status403Forbidden, "admin_needs_2fa",
                "An admin of Dalan needs the second factor. Turn it on in \"Login and security\" first.");
    }
}
