using System.IO.Compression;
using Dalan.Identity.Contracts;
using Dalan.Relay.BotApi;
using Dalan.Relay.Bots;
using Dalan.Relay.Builder;
using Dalan.Relay.Buttons;
using Dalan.Relay.ButtonIcons;
using Dalan.Relay.Chats;
using Dalan.Relay.ClientApi;
using Dalan.Relay.Contracts;
using Dalan.Relay.Data;
using Dalan.Relay.Files;
using Dalan.Relay.Live;
using Dalan.Relay.Merge;
using Dalan.Relay.Mcp;
using Dalan.Relay.Outbox;
using Dalan.Relay.Passkeys;
using Dalan.Relay.Queue;
using Dalan.Relay.Showcase;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dalan.Relay;

/// <summary>Entry point of the Relay service. The host calls these methods.</summary>
public static class RelayService
{
    public static IServiceCollection AddRelayService(this IServiceCollection services)
    {
        services.AddOptions<RelayOptions>().BindConfiguration("Relay")
            .Validate<IConfiguration>((options, configuration) => !FileView.IsUnder(options.FileViewHost, configuration["Admin:SiteUrl"]),
                "Relay:FileViewHost must be another registered domain than the host of Admin:SiteUrl (SEC-16): an HTML file could set cookies for Dalan.")
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.AddPooledDbContextFactory<RelayDb>((provider, options) => options
            .UseNpgsql(
                provider.GetRequiredService<IConfiguration>().GetConnectionString("Dalan"),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", RelayDb.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddSingleton<IUpdateQueue, InMemoryUpdateQueue>();
        services.AddSingleton<BotRegistry>();
        services.AddSingleton<BotIcons>();
        services.AddSingleton<BuilderBots>();
        services.AddSingleton<ButtonIconStore>();
        services.AddSingleton<IconConverter>();
        services.AddSingleton<NewBotNotice>();
        services.AddMcpDoor();
        services.AddSingleton<SuspendedBots>();
        services.AddSingleton<BotLocks>();
        services.AddSingleton<BotPasskeys>();
        services.AddSingleton<IBotAdmin, BotAdmin>();
        services.AddSingleton<ChatService>();
        services.AddSingleton<DeliveryMarks>();
        services.AddSingleton<BotPresence>();
        services.AddSingleton<ButtonPresses>();
        services.AddSingleton<FileStore>();
        services.AddSingleton<UserFiles>();
        services.AddDataProtection();
        // REL-87: only the means to compress one answer (CompressedJson); there is no middleware.
        services.AddResponseCompression();
        // Fastest misses repeated menus across message boundaries (REL-87).
        services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
        services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
        services.AddSingleton<FileView>();
        services.AddSingleton<IFileViewHost>(provider => provider.GetRequiredService<FileView>());
        services.AddSingleton<FileSweeper>();
        services.AddHostedService(provider => provider.GetRequiredService<FileSweeper>());
        services.AddSingleton<QueueLoader>();
        services.AddSingleton<RateLimits>();
        services.AddSingleton<IBotGateway, BotGateway>();
        services.AddSingleton<AccountMerge>();
        services.AddSingleton<IUserHoldings>(provider => provider.GetRequiredService<AccountMerge>());
        services.AddSingleton<IUserMergeListener>(provider => provider.GetRequiredService<AccountMerge>());
        services.AddSingleton<IMessageNotifier, InMemoryMessageNotifier>();
        services.AddSingleton<OutboxWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<OutboxWorker>());
        services.AddSingleton<HistorySweeper>();
        services.AddHostedService(provider => provider.GetRequiredService<HistorySweeper>());
        services.AddSingleton<ExpirySweeper>();
        services.AddHostedService(provider => provider.GetRequiredService<ExpirySweeper>());
        return services;
    }

    /// <summary>
    /// SEC-16: a request to the view host goes to the file viewer and nowhere else in Dalan. Put it before the sites
    /// (the view host is under the sites domain) and before the host's own pages, headers and session;
    /// <paramref name="branch"/> adds what every request still needs (the per-address limit).
    /// </summary>
    public static IApplicationBuilder UseFileView(this IApplicationBuilder app, Action<IApplicationBuilder> branch)
    {
        var view = app.ApplicationServices.GetRequiredService<FileView>();
        return app.MapWhen(http => view.IsViewHost(http.Request.Host), viewer =>
        {
            branch(viewer);
            viewer.Run(FileView.ServeAsync);
        });
    }

    public static IEndpointRouteBuilder MapRelayService(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapBotApi();
        endpoints.MapClientApi();
        endpoints.MapPublicShowcase();
        endpoints.MapPublicBotIcon();
        return endpoints;
    }

    /// <summary>OPS-07, Q-07 and LIVE-04: applies this service's migrations, reloads the queues, wakes the outbox worker. The host calls it before the server is ready.</summary>
    public static async Task StartAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var dbFactory = services.GetRequiredService<IDbContextFactory<RelayDb>>();
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
            await db.Database.MigrateAsync(cancellationToken);

        await services.GetRequiredService<SuspendedBots>().LoadAsync(cancellationToken);
        await services.GetRequiredService<BotLocks>().LoadAsync(cancellationToken);
        await services.GetRequiredService<QueueLoader>().LoadAsync(cancellationToken);

        // LIVE-04: events that an earlier run saved but did not pass on.
        services.GetRequiredService<OutboxWorker>().Wake();
    }
}
