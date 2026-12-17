using Dalan.Identity.Contracts;
using Dalan.Sites.Contracts;
using Dalan.Sites.Data;
using Dalan.Sites.Demos;
using Dalan.Sites.Domains;
using Dalan.Sites.Downloads;
using Dalan.Sites.Login;
using Dalan.Sites.MySites;
using Dalan.Sites.Names;
using Dalan.Sites.Passkeys;
using Dalan.Sites.Proxy;
using Dalan.Sites.Tunnel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Dalan.Sites;

/// <summary>Entry point of the Sites service. The host calls these methods.</summary>
public static class SitesService
{
    public static IServiceCollection AddSitesService(this IServiceCollection services)
    {
        services.AddOptions<SitesOptions>().BindConfiguration("Sites")
            .Validate<IConfiguration>((options, configuration) => !IsUnderDalan(options.Domain, configuration["Admin:SiteUrl"]),
                "Sites:Domain must be another registered domain than the host of Admin:SiteUrl (SITE-13): a site's script could set cookies for Dalan.")
            .Validate<IConfiguration>((options, configuration) => !IsUnderDalan(options.DemoHost, configuration["Admin:SiteUrl"]),
                "Sites:DemoHost must not be Dalan's own host or a name under it (SITE-18): the demo host takes every request of its host.")
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.AddPooledDbContextFactory<SitesDb>((provider, options) => options
            .UseNpgsql(
                provider.GetRequiredService<IConfiguration>().GetConnectionString("Dalan"),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", SitesDb.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddSingleton<NewSiteNotice>();
        services.AddSingleton<SiteBook>();
        services.AddSingleton<SiteHoldings>();
        services.AddSingleton<IUserHoldings>(provider => provider.GetRequiredService<SiteHoldings>());
        services.AddSingleton<IUserMergeListener>(provider => provider.GetRequiredService<SiteHoldings>());
        services.AddSingleton<DemoBook>();
        services.AddSingleton<TunnelHub>();
        services.AddSingleton<Updates.AgentReports>();
        services.AddSingleton<Updates.AgentAlerts>();
        services.AddSingleton<ISiteAdmin, SiteAdmin>();
        services.AddSingleton<SiteProxy>();
        services.AddSingleton<Traffic.SiteTraffic>();
        // SITE-26: the proxy login; AUTH-40: what Identity asks of a site.
        services.AddDataProtection();
        services.AddSingleton<SiteLogins>();
        services.AddSingleton<ISiteDirectory>(provider => provider.GetRequiredService<SiteLogins>());
        services.AddSingleton<LoginGate>();
        // SITE-29 to SITE-36: only the owner, with a passkey; TG-27 makes links through IPasskeyLinks.
        services.AddSingleton<PasskeyStore>();
        services.AddSingleton<PasskeyLimit>();
        services.AddSingleton<PasskeyGate>();
        services.AddSingleton<ConsoleLocks>();
        services.AddSingleton<PasskeyLinks>();
        services.AddSingleton<IPasskeyLinks>(provider => provider.GetRequiredService<PasskeyLinks>());
        // SITE-64, SITE-65: a bot's passkey check (REL-69) runs on the owner's console site.
        services.AddSingleton<BotPasskeyChecks>();
        services.AddSingleton<IBotPasskeyChecks>(provider => provider.GetRequiredService<BotPasskeyChecks>());
        // SITE-46 to SITE-51: own domains of sites.
        services.AddSingleton<IDomainLookup, DnsLookup>();
        services.AddSingleton<ICertificateProbe, CertificateProbe>();
        services.AddSingleton<CustomDomains>();
        services.AddSingleton<DomainCheckLimit>();
        services.AddSingleton<DomainNotice>();
        services.AddHostedService<DomainRecheck>();
        return services;
    }

    /// <summary>
    /// SITE-08: a request to a site host goes to the site and nowhere else in Dalan. Put it before the host's own
    /// pages and headers; <paramref name="branch"/> adds what every site request still needs (the per-address limit).
    /// </summary>
    public static IApplicationBuilder UseSites(this IApplicationBuilder app, Action<IApplicationBuilder> branch)
    {
        var options = app.ApplicationServices.GetRequiredService<IOptionsMonitor<SitesOptions>>();
        var domains = app.ApplicationServices.GetRequiredService<CustomDomains>();
        // SITE-49: an active own domain is a site host too.
        string? SiteOf(HttpContext http) => SiteProxy.SiteOf(http.Request.Host, options.CurrentValue) ?? domains.SiteOf(http.Request.Host.Host);
        return app.MapWhen(
            http => SiteProxy.IsDemoHost(http.Request.Host, options.CurrentValue) || SiteOf(http) is not null,
            site =>
            {
                branch(site);
                site.Run(http => SiteProxy.IsDemoHost(http.Request.Host, options.CurrentValue)
                    ? http.RequestServices.GetRequiredService<SiteProxy>().HandleDemoAsync(http)
                    : http.RequestServices.GetRequiredService<SiteProxy>().HandleAsync(http, SiteOf(http) ?? ""));
            });
    }

    public static IEndpointRouteBuilder MapSitesService(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapTunnel();
        endpoints.MapMySites();
        endpoints.MapPasskeys();
        endpoints.MapCertificateCheck();
        endpoints.MapDomains();
        endpoints.MapAgentDownloads();
        return endpoints;
    }

    /// <summary>OPS-07: applies this service's migrations. The host calls it before the server is ready.</summary>
    public static async Task StartAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var db = await services.GetRequiredService<IDbContextFactory<SitesDb>>().CreateDbContextAsync(cancellationToken);
        await db.Database.MigrateAsync(cancellationToken);
        await services.GetRequiredService<SiteLogins>().LoadAsync(cancellationToken);
        await services.GetRequiredService<PasskeyStore>().LoadAsync(cancellationToken);
        await services.GetRequiredService<CustomDomains>().LoadAsync(cancellationToken);
    }

    /// <summary>SITE-13: true when the sites domain is Dalan's own host or a name under it.</summary>
    internal static bool IsUnderDalan(string sitesDomain, string? siteUrl)
    {
        if (sitesDomain.Length == 0 || !Uri.TryCreate(siteUrl, UriKind.Absolute, out var url)) return false;
        var sites = SitesOptions.HostOnly(sitesDomain).ToLowerInvariant();
        var dalan = url.Host.ToLowerInvariant();
        return sites == dalan || sites.EndsWith("." + dalan, StringComparison.Ordinal);
    }
}
