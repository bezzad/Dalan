using System.Globalization;
using System.Net;
using System.Text.Json.Serialization;
using Dalan.Admin.Contracts;
using Dalan.Admin.ServerBackups;
using Dalan.Admin.Data;
using Dalan.Admin.Settings;
using Dalan.Admin.Showcase;
using Dalan.Identity.Contracts;
using Dalan.Relay.Contracts;
using Dalan.Sites.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.AdminApi;

internal sealed record SettingValueRequest(string? Value);

internal sealed record BuilderRequest(bool? Approve);

internal sealed record SuspendRequest(bool? Suspended);

internal sealed record SettingsResponse(IEnumerable<SettingEntry> Settings);

internal sealed record AccessRowJson(
    long Id, string Actor, long? ActorId, string? Phone, string? Email, string Address, int? Port, DateTimeOffset At);

internal sealed record AuditRowJson(long Id, long UserId, string Action, string Target, string? Detail, DateTimeOffset At);

internal sealed record RowsResponse<T>(IEnumerable<T> Rows);

/// <summary>ADM-11: a user as Identity gives it, with the count of bots from Relay.</summary>
internal sealed record UserJson(
    long Id,
    string? Phone,
    string? Email,
    string Name,
    string? Username,
    DateTimeOffset CreatedAt,
    BuilderState Builder,
    DateTimeOffset? BuilderRequestedAt,
    bool Suspended,
    int Bots,
    DateTimeOffset? LastActiveAt);

internal sealed record UsersResponse(IEnumerable<UserJson> Users);

internal sealed record BotsResponse(IEnumerable<AdminBot> Bots);

/// <summary>ADM-20.</summary>
internal sealed record UserDetailResponse(UserJson User, IEnumerable<AdminBot> Bots);

/// <summary>ADM-20. The owner is null only when the user row is gone.</summary>
internal sealed record BotDetailResponse(AdminBot Bot, UserJson? Owner);

/// <summary>ADM-19, CLI-82: the counts of the admin overview.</summary>
internal sealed record OverviewJson(
    int Users,
    [property: JsonPropertyName("users_new_7d")] int UsersNew7d,
    int Bots,
    int BotsOnline,
    int BuilderRequests,
    int ShowcaseRequests,
    int UnreadMessages,
    int SitesOnline);

internal sealed record ShowcaseResponse(IEnumerable<ShowcaseRequest> Entries);

/// <summary>ADM-30: one version and channel; the failure rate is failure, rollback and blocked over all tries, in whole percent.</summary>
internal sealed record AgentUpdateJson(string Version, string Channel, int Tries, int Successes, int FailurePercent, bool Halted, bool Public);

internal sealed record AgentUpdatesResponse(IEnumerable<AgentUpdateJson> Versions);

/// <summary>ADM-05 to ADM-13: the one admin door. Identity and Relay keep their data; Admin calls their contracts.</summary>
internal static class AdminEndpoints
{
    public static void MapAdminApi(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup("/api/admin").RequireAuthorization().AddEndpointFilter<AdminFilter>();
        admin.MapGet("/overview", OverviewAsync);
        admin.MapGet("/settings", (SettingsCatalog catalog) => AdminJson.Ok(new SettingsResponse(catalog.List())));
        admin.MapPut("/settings/{key}", SetSettingAsync);
        admin.MapDelete("/settings/{key}", ResetSettingAsync);
        admin.MapGet("/audit", AuditAsync);
        admin.MapGet("/access-log", AccessLogAsync);
        admin.MapGet("/users", UsersAsync);
        admin.MapGet("/users/{userId:long}", UserAsync);
        admin.MapPost("/users/{userId:long}/builder", SetBuilderAsync);
        admin.MapPost("/users/{userId:long}/suspend", SuspendUserAsync);
        admin.MapGet("/bots", BotsAsync);
        admin.MapGet("/bots/{botId:long}", BotAsync);
        admin.MapPost("/bots/{botId:long}/suspend", SuspendBotAsync);
        admin.MapGet("/agent-updates", AgentUpdatesAsync);
        admin.MapPost("/agent-updates/{version}/resume", ResumeAgentVersionAsync);
        admin.MapPost("/agent-updates/{version}/public", MakeAgentVersionPublicAsync);
        admin.MapGet("/showcase", ShowcaseAsync);
        admin.MapPost("/showcase/{botId:long}", ReviewShowcaseAsync);
        admin.MapShowcase();
        admin.MapBackups();
    }

    /// <summary>"New" users of the overview card: made in the last 7 days (CLI-82).</summary>
    private static readonly TimeSpan NewUserTime = TimeSpan.FromDays(7);

    /// <summary>ADM-19: each service counts its own data through its contract; the support messages are Admin's own.</summary>
    private static async Task<IResult> OverviewAsync(
        HttpContext http, IUserAdmin users, IBotAdmin bots, ISiteAdmin sites, IDbContextFactory<AdminDb> dbFactory, TimeProvider time)
    {
        var cancel = http.RequestAborted;
        var userCounts = await users.CountAsync(time.GetUtcNow() - NewUserTime, cancel);
        var botCounts = await bots.CountAsync(cancel);
        await using var db = await dbFactory.CreateDbContextAsync(cancel);
        var unread = await db.ContactMessages.CountAsync(m => !m.Read && !m.AwaitingGuestProof, cancel);
        return AdminJson.Ok(new OverviewJson(
            userCounts.Users, userCounts.NewUsers, botCounts.Bots, botCounts.Online, userCounts.BuilderRequests,
            botCounts.ShowcaseRequests, unread, sites.CountOnline()));
    }

    private static readonly string[] AccessFilters = ["user", "bot", "phone", "email", "address"];

    private static IResult SettingNotFound() => AdminJson.NotFound("setting_not_found",
        "There is no editable setting with this key. GET /api/admin/settings lists them.");

    private static async Task<IResult> SetSettingAsync(string key, HttpContext http, SettingsService settings)
    {
        if (await AdminJson.ReadAsync<SettingValueRequest>(http) is not { Value: { } value })
            return AdminJson.BadRequest("""Send JSON like {"value": "4096"}.""");

        var (outcome, entry, rule) = await settings.SetAsync(AdminFilter.UserId(http), key, value, http.RequestAborted);
        return outcome switch
        {
            SettingsService.Outcome.Done => AdminJson.Ok(entry),
            SettingsService.Outcome.BadValue => AdminJson.Error(StatusCodes.Status400BadRequest, "bad_value",
                $"{entry!.Key} must be {rule}."),
            SettingsService.Outcome.OutOfRange => AdminJson.Error(StatusCodes.Status400BadRequest, "out_of_range",
                $"{entry!.Key} must be {rule}."),
            _ => SettingNotFound(),
        };
    }

    private static async Task<IResult> ResetSettingAsync(string key, HttpContext http, SettingsService settings) =>
        await settings.ResetAsync(AdminFilter.UserId(http), key, http.RequestAborted) is { } entry
            ? AdminJson.Ok(entry)
            : SettingNotFound();

    /// <summary>ADM-09: newest first; "before" gives the next page.</summary>
    private static async Task<IResult> AuditAsync(
        HttpContext http, IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options)
    {
        if (!TryNumber(http.Request.Query["before"], out var before)) return AdminJson.BadRequest("\"before\" must be a row id.");

        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var rows = await db.Audit.AsNoTracking()
            .Where(a => before == null || a.Id < before)
            .OrderByDescending(a => a.Id)
            .Take(options.CurrentValue.PageSize)
            .Select(a => new AuditRowJson(a.Id, a.UserId, a.Action, a.Target, a.Detail, a.At))
            .ToListAsync(http.RequestAborted);
        return AdminJson.Ok(new RowsResponse<AuditRowJson>(rows));
    }

    /// <summary>ADM-10: exactly one of user, bot, phone, email or address; newest first.</summary>
    private static async Task<IResult> AccessLogAsync(
        HttpContext http, IDbContextFactory<AdminDb> dbFactory, IUserAdmin users, IOptionsMonitor<AdminOptions> options)
    {
        var query = http.Request.Query;
        var filters = AccessFilters.Where(query.ContainsKey).ToList();
        const string Help =
            "Send exactly one of user=<id>, bot=<id>, phone=<number>, email=<address> or address=<ip>, and optionally before=<row id>.";
        if (filters.Count != 1 || !TryNumber(query["before"], out var before)) return AdminJson.BadRequest(Help);

        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var rows = db.AccessLog.AsNoTracking().Where(e => before == null || e.Id < before);
        var text = query[filters[0]].ToString();
        switch (filters[0])
        {
            case "user" or "bot":
                if (!TryNumber(text, out var id) || id is null) return AdminJson.BadRequest(Help);
                var actor = filters[0] == "user" ? AccessActor.User : AccessActor.Bot;
                rows = rows.Where(e => e.Actor == actor && e.ActorId == id);
                break;
            case "phone":
                if (users.NormalizePhone(text) is not { } phone) return AdminJson.BadRequest(Help);
                rows = rows.Where(e => e.Phone == phone);
                break;
            case "email":
                if (users.NormalizeEmail(text) is not { } email) return AdminJson.BadRequest(Help);
                rows = rows.Where(e => e.Email == email);
                break;
            default:
                if (!IPAddress.TryParse(text, out var address)) return AdminJson.BadRequest(Help);
                if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
                rows = rows.Where(e => e.Address == address);
                break;
        }

        var page = await rows.OrderByDescending(e => e.Id).Take(options.CurrentValue.PageSize).ToListAsync(http.RequestAborted);
#pragma warning disable CA1308 // Lower case names in JSON, like every other enum value of the API.
        return AdminJson.Ok(new RowsResponse<AccessRowJson>(page.Select(e => new AccessRowJson(
            e.Id, e.Actor.ToString().ToLowerInvariant(), e.Actor is AccessActor.Phone or AccessActor.Email ? null : e.ActorId, e.Phone, e.Email,
            e.Address.ToString(), e.Port, e.At))));
#pragma warning restore CA1308
    }

    /// <summary>ADM-11: newest first, "before" gives the next page; "builder=requested" lists open requests, oldest first.</summary>
    private static async Task<IResult> UsersAsync(
        HttpContext http, IUserAdmin users, IBotAdmin bots, IOptionsMonitor<AdminOptions> options)
    {
        var limit = options.CurrentValue.PageSize;
        var query = http.Request.Query;
        var cancel = http.RequestAborted;
        if (query["builder"] == "requested")
            return AdminJson.Ok(new UsersResponse(await WithBotsAsync(await users.BuilderRequestsAsync(limit, cancel), bots, cancel)));
        if (!TryNumber(query["before"], out var before)) return AdminJson.BadRequest("\"before\" must be a user id.");

        var page = await users.SearchAsync(query["q"].ToString(), before, limit, cancel);
        return AdminJson.Ok(new UsersResponse(await WithBotsAsync(page, bots, cancel)));
    }

    /// <summary>ADM-20: the user and every bot they own.</summary>
    private static async Task<IResult> UserAsync(long userId, HttpContext http, IUserAdmin users, IBotAdmin bots)
    {
        var cancel = http.RequestAborted;
        if (await users.FindAsync(userId, cancel) is not { } user) return UserNotFound();
        var owned = await bots.OwnedByAsync(userId, cancel);
        return AdminJson.Ok(new UserDetailResponse(ToJson(user, owned.Count), owned));
    }

    /// <summary>ADM-11: Identity knows the users, Relay counts their bots; they meet here.</summary>
    internal static async Task<IEnumerable<UserJson>> WithBotsAsync(
        IReadOnlyList<AdminUser> users, IBotAdmin bots, CancellationToken cancellationToken)
    {
        var counts = await bots.CountByOwnerAsync([.. users.Select(u => u.Id)], cancellationToken);
        return users.Select(u => ToJson(u, counts.GetValueOrDefault(u.Id)));
    }

    private static async Task<UserJson> WithBotsAsync(AdminUser user, IBotAdmin bots, CancellationToken cancellationToken) =>
        (await WithBotsAsync([user], bots, cancellationToken)).Single();

    private static UserJson ToJson(AdminUser u, int bots) => new(
        u.Id, u.Phone, u.Email, u.Name, u.Username, u.CreatedAt, u.Builder, u.BuilderRequestedAt, u.Suspended, bots, u.LastActiveAt);

    private static async Task<IResult> SetBuilderAsync(long userId, HttpContext http, IUserAdmin users, IBotAdmin bots, IAuditLog audit)
    {
        if (await AdminJson.ReadAsync<BuilderRequest>(http) is not { Approve: { } approve })
            return AdminJson.BadRequest("""Send JSON like {"approve": true}.""");

        if (await users.SetBuilderAsync(userId, approve, http.RequestAborted) is not { } user) return UserNotFound();
        await audit.RecordAsync(AdminFilter.UserId(http), approve ? "builder.approve" : "builder.refuse", UserTarget(userId), null,
            http.RequestAborted);
        return AdminJson.Ok(await WithBotsAsync(user, bots, http.RequestAborted));
    }

    /// <summary>AUTH-20: Identity ends the sessions, Relay ends the live streams.</summary>
    private static async Task<IResult> SuspendUserAsync(
        long userId, HttpContext http, IUserAdmin users, IBotAdmin bots, IAuditLog audit)
    {
        if (await AdminJson.ReadAsync<SuspendRequest>(http) is not { Suspended: { } suspended })
            return AdminJson.BadRequest("""Send JSON like {"suspended": true}.""");
        var adminId = AdminFilter.UserId(http);
        if (adminId == userId) return AdminJson.BadRequest("An admin cannot suspend their own account.");

        if (await users.SetSuspendedAsync(userId, suspended, http.RequestAborted) is not { } user) return UserNotFound();
        if (suspended) bots.EndUserStreams(userId);
        await audit.RecordAsync(adminId, suspended ? "user.suspend" : "user.unsuspend", UserTarget(userId), null, http.RequestAborted);
        return AdminJson.Ok(await WithBotsAsync(user, bots, http.RequestAborted));
    }

    /// <summary>ADM-12: newest first, "before" gives the next page.</summary>
    private static async Task<IResult> BotsAsync(HttpContext http, IBotAdmin bots, IOptionsMonitor<AdminOptions> options)
    {
        var query = http.Request.Query;
        if (!TryNumber(query["before"], out var before)) return AdminJson.BadRequest("\"before\" must be a bot id.");
        return AdminJson.Ok(new BotsResponse(
            await bots.SearchAsync(query["q"].ToString(), before, options.CurrentValue.PageSize, http.RequestAborted)));
    }

    /// <summary>ADM-20: the bot and its owner.</summary>
    private static async Task<IResult> BotAsync(long botId, HttpContext http, IUserAdmin users, IBotAdmin bots)
    {
        var cancel = http.RequestAborted;
        if (await bots.FindAsync(botId, cancel) is not { } bot) return BotNotFound();
        var owner = await users.FindAsync(bot.OwnerUserId, cancel);
        return AdminJson.Ok(new BotDetailResponse(bot, owner is null ? null : await WithBotsAsync(owner, bots, cancel)));
    }

    private static async Task<IResult> SuspendBotAsync(long botId, HttpContext http, IBotAdmin bots, IAuditLog audit)
    {
        if (await AdminJson.ReadAsync<SuspendRequest>(http) is not { Suspended: { } suspended })
            return AdminJson.BadRequest("""Send JSON like {"suspended": true}.""");

        if (await bots.SetSuspendedAsync(botId, suspended, http.RequestAborted) is not { } bot) return BotNotFound();
        await audit.RecordAsync(AdminFilter.UserId(http), suspended ? "bot.suspend" : "bot.unsuspend",
            string.Create(CultureInfo.InvariantCulture, $"bot {botId}"), null, http.RequestAborted);
        return AdminJson.Ok(bot);
    }

    /// <summary>ADM-30.</summary>
    private static async Task<IResult> AgentUpdatesAsync(HttpContext http, ISiteAdmin sites) =>
        AdminJson.Ok(new AgentUpdatesResponse((await sites.AgentUpdatesAsync(http.RequestAborted)).Select(v => new AgentUpdateJson(
            v.Version, v.Channel, v.Tries, v.Successes,
            v.Tries == 0 ? 0 : (int)Math.Round((v.Tries - v.Successes) * 100.0 / v.Tries), v.Halted, v.Public))));

    /// <summary>ADM-31: an admin offers a halted version again.</summary>
    private static async Task<IResult> ResumeAgentVersionAsync(string version, HttpContext http, ISiteAdmin sites, IAuditLog audit)
    {
        if (!await sites.ResumeAgentVersionAsync(version, http.RequestAborted))
            return AdminJson.NotFound("not_halted", "This agent version is not halted.");
        await audit.RecordAsync(AdminFilter.UserId(http), "agent.resume", $"agent {version}", null, http.RequestAborted);
        return AdminJson.Ok(new { version });
    }

    /// <summary>ADM-32: an admin makes a version public: every agent is offered it, not only beta users.</summary>
    private static async Task<IResult> MakeAgentVersionPublicAsync(string version, HttpContext http, ISiteAdmin sites, IAuditLog audit)
    {
        if (!await sites.MakeAgentVersionPublicAsync(version, http.RequestAborted))
            return AdminJson.BadRequest("The version must be like 1.130.0.");
        await audit.RecordAsync(AdminFilter.UserId(http), "agent.public", $"agent {version}", null, http.RequestAborted);
        return AdminJson.Ok(new { version });
    }

    /// <summary>ADM-13.</summary>
    private static async Task<IResult> ShowcaseAsync(HttpContext http, IBotAdmin bots, IOptionsMonitor<AdminOptions> options) =>
        AdminJson.Ok(new ShowcaseResponse(await bots.ShowcaseRequestsAsync(options.CurrentValue.PageSize, http.RequestAborted)));

    private static async Task<IResult> ReviewShowcaseAsync(long botId, HttpContext http, IBotAdmin bots, IAuditLog audit)
    {
        if (await AdminJson.ReadAsync<BuilderRequest>(http) is not { Approve: { } approve })
            return AdminJson.BadRequest("""Send JSON like {"approve": true}.""");

        if (!await bots.ReviewShowcaseAsync(botId, approve, http.RequestAborted))
            return AdminJson.NotFound("showcase_not_found", "This bot has no showcase entry.");
        await audit.RecordAsync(AdminFilter.UserId(http), approve ? "showcase.approve" : "showcase.refuse",
            string.Create(CultureInfo.InvariantCulture, $"bot {botId}"), null, http.RequestAborted);
        return Results.NoContent();
    }

    private static IResult BotNotFound() => AdminJson.NotFound("bot_not_found", "There is no bot with this id.");

    private static IResult UserNotFound() => AdminJson.NotFound("user_not_found", "There is no user with this id.");

    private static string UserTarget(long userId) => string.Create(CultureInfo.InvariantCulture, $"user {userId}");

    /// <summary>True for no value (null) or a whole number of 0 or more.</summary>
    private static bool TryNumber(string? text, out long? value)
    {
        value = null;
        if (string.IsNullOrEmpty(text)) return true;
        if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) return false;
        value = number;
        return true;
    }
}
