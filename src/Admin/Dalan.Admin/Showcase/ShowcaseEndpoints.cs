using System.Globalization;
using Dalan.Admin.AdminApi;
using Dalan.Admin.Contracts;
using Dalan.Relay.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.Showcase;

internal sealed record MoveRequest(bool? Up);

internal sealed record OwnBotRequest(long? BotId, string? Description, string? Category);

internal sealed record PublicShowcaseResponse(IEnumerable<ShowcaseItemJson> Entries);

internal sealed record ShowcaseLimits(int Name, int Text, int PictureKb);

/// <summary>ADM-42: no pictures keeps the present ones; an empty change takes them away.</summary>
internal sealed record BotPicturesRequest(PicturesChange? Pictures, string? AltFa, string? AltEn);

/// <summary>ADM-37, ADM-39, ADM-40: the whole showcase as the admin's page draws it.</summary>
internal sealed record ListedResponse(
    IEnumerable<ShowcaseItemJson> Entries, IEnumerable<ShowcaseBot> Bots, IEnumerable<ShowcaseBot> OwnBots, IEnumerable<string> Categories,
    ShowcaseLimits Limits);

/// <summary>
/// ADM-36 to ADM-42. The public part needs no session and knows no caller, so it writes no access log row (like REL-43).
/// Every change answers with the fresh list, so a page never goes on with a stale one.
/// </summary>
internal static class ShowcaseEndpoints
{
    public static void MapPublicShowcase(this IEndpointRouteBuilder endpoints)
    {
        var showcase = endpoints.MapGroup("/api/public/showcase");
        showcase.MapGet("", async (HttpContext http, ShowcaseItems items) =>
            AdminJson.Ok(new PublicShowcaseResponse(await items.ListAsync(http.RequestAborted))));
        showcase.MapGet("/{id:long}/picture", PictureAsync);
    }

    /// <summary>In the admin group (session, second factor, access log).</summary>
    public static void MapShowcase(this RouteGroupBuilder admin)
    {
        var showcase = admin.MapGroup("/showcase");
        showcase.MapGet("/listed", (HttpContext http, ShowcaseItems items, IBotAdmin bots, IOptionsMonitor<AdminOptions> options) =>
            ListedAsync(http, items, bots, options));
        showcase.MapPost("/entries", (HttpContext http, ShowcaseItems items, IBotAdmin bots, IAuditLog audit, IOptionsMonitor<AdminOptions> options) =>
            SaveAsync(null, http, items, bots, audit, options));
        showcase.MapPut("/entries/{id:long}", (long id, HttpContext http, ShowcaseItems items, IBotAdmin bots, IAuditLog audit, IOptionsMonitor<AdminOptions> options) =>
            SaveAsync(id, http, items, bots, audit, options));
        showcase.MapPost("/entries/{id:long}/move", MoveAsync);
        showcase.MapDelete("/entries/{id:long}", RemoveAsync);
        showcase.MapPost("/bots", AddBotAsync);
        showcase.MapPost("/bots/{botId:long}/move", MoveBotAsync);
        showcase.MapPut("/bots/{botId:long}/pictures", SetBotPicturesAsync);
    }

    private static async Task<IResult> PictureAsync(long id, HttpContext http, ShowcaseItems items)
    {
        if (await items.PictureAsync(id, http.Request.Query["lang"], http.RequestAborted) is not { } picture) return NotFound();
        http.Response.Headers.CacheControl = "public, max-age=300";
        return Results.Bytes(picture.Bytes, picture.Type);
    }

    private static async Task<IResult> ListedAsync(HttpContext http, ShowcaseItems items, IBotAdmin bots, IOptionsMonitor<AdminOptions> options)
    {
        var showcase = await bots.ShowcaseBotsAsync(AdminFilter.UserId(http), http.RequestAborted);
        var limits = options.CurrentValue;
        return AdminJson.Ok(new ListedResponse(
            await items.ListAsync(http.RequestAborted), showcase.Listed, showcase.Own, showcase.Categories,
            new ShowcaseLimits(limits.ShowcaseNameMaxLength, limits.ShowcaseTextMaxLength, limits.ShowcasePictureMaxKb)));
    }

    private static async Task<IResult> SaveAsync(
        long? id, HttpContext http, ShowcaseItems items, IBotAdmin bots, IAuditLog audit, IOptionsMonitor<AdminOptions> options)
    {
        var limits = options.CurrentValue;
        var (outcome, saved, address) = await items.SaveAsync(id, await AdminJson.ReadAsync<ShowcaseItemRequest>(http), http.RequestAborted);
        switch (outcome)
        {
            case ShowcaseOutcome.NotFound: return NotFound();
            case ShowcaseOutcome.Exists:
                return AdminJson.Error(StatusCodes.Status409Conflict, "showcase_exists", "This address is already in the showcase.");
            case ShowcaseOutcome.BadAddress:
                return AdminJson.Error(StatusCodes.Status400BadRequest, "bad_site_address",
                    $"The address must be a full one like https://example.ir, with https and at most {limits.ShowcaseTextMaxLength} characters.");
            case ShowcaseOutcome.BadPicture: return BadPicture(limits);
            case ShowcaseOutcome.BadText:
                return BadText($"Send \"kind\" (site or game) and, in \"fa\" and \"en\", a \"name\" of 1 to {limits.ShowcaseNameMaxLength} characters and a \"line\" and an \"alt\" of 1 to {limits.ShowcaseTextMaxLength}.");
        }

        await audit.RecordAsync(AdminFilter.UserId(http), id is null ? "showcase.add" : "showcase.edit", ItemTarget(saved), address, http.RequestAborted);
        return await ListedAsync(http, items, bots, options);
    }

    private static async Task<IResult> MoveAsync(
        long id, HttpContext http, ShowcaseItems items, IBotAdmin bots, IAuditLog audit, IOptionsMonitor<AdminOptions> options)
    {
        if (await AdminJson.ReadAsync<MoveRequest>(http) is not { Up: { } up }) return BadMove();
        if (await items.MoveAsync(id, up, http.RequestAborted) is not { } address) return NotFound();
        await audit.RecordAsync(AdminFilter.UserId(http), "showcase.move", ItemTarget(id), $"{address} {Way(up)}", http.RequestAborted);
        return await ListedAsync(http, items, bots, options);
    }

    private static async Task<IResult> RemoveAsync(
        long id, HttpContext http, ShowcaseItems items, IBotAdmin bots, IAuditLog audit, IOptionsMonitor<AdminOptions> options)
    {
        if (await items.RemoveAsync(id, http.RequestAborted) is not { } address) return NotFound();
        await audit.RecordAsync(AdminFilter.UserId(http), "showcase.remove", ItemTarget(id), address, http.RequestAborted);
        return await ListedAsync(http, items, bots, options);
    }

    private static async Task<IResult> AddBotAsync(
        HttpContext http, ShowcaseItems items, IBotAdmin bots, IAuditLog audit, IOptionsMonitor<AdminOptions> options)
    {
        var request = await AdminJson.ReadAsync<OwnBotRequest>(http);
        var botId = request?.BotId ?? 0;
        var category = request?.Category?.Trim() ?? "";
        var added = await bots.AddToShowcaseAsync(AdminFilter.UserId(http), botId, request?.Description?.Trim() ?? "", category, http.RequestAborted);
        if (added == ShowcaseAdd.BadText) return BadText("Send \"bot_id\", a short \"description\" and one of the showcase categories.");
        if (added == ShowcaseAdd.NotFound)
            return AdminJson.NotFound("bot_not_found", "You have no public bot with this id that can be added. Another builder's bot comes through its request.");
        await audit.RecordAsync(AdminFilter.UserId(http), "showcase.add", BotTarget(botId), category, http.RequestAborted);
        return await ListedAsync(http, items, bots, options);
    }

    private static async Task<IResult> MoveBotAsync(
        long botId, HttpContext http, ShowcaseItems items, IBotAdmin bots, IAuditLog audit, IOptionsMonitor<AdminOptions> options)
    {
        if (await AdminJson.ReadAsync<MoveRequest>(http) is not { Up: { } up }) return BadMove();
        if (!await bots.MoveShowcaseAsync(botId, up, http.RequestAborted)) return NotFound();
        await audit.RecordAsync(AdminFilter.UserId(http), "showcase.move", BotTarget(botId), Way(up), http.RequestAborted);
        return await ListedAsync(http, items, bots, options);
    }

    /// <summary>ADM-42: the picture of the public list only; Relay keeps it, and the bot's own icon stays.</summary>
    private static async Task<IResult> SetBotPicturesAsync(
        long botId, HttpContext http, ShowcaseItems items, IBotAdmin bots, IAuditLog audit, IOptionsMonitor<AdminOptions> options)
    {
        var limits = options.CurrentValue;
        if (await AdminJson.ReadAsync<BotPicturesRequest>(http) is not { } request) return AdminJson.BadRequest("Send \"pictures\", \"alt_fa\" and \"alt_en\".");
        var set = await bots.SetShowcasePicturesAsync(botId, request.Pictures, request.AltFa?.Trim() ?? "", request.AltEn?.Trim() ?? "",
            new ShowcasePictureLimits(limits.ShowcasePictureMaxKb, limits.ShowcasePictureMaxSide, limits.ShowcaseTextMaxLength), http.RequestAborted);
        if (set == ShowcaseSet.NotFound) return NotFound();
        if (set == ShowcaseSet.BadPicture) return BadPicture(limits);
        if (set == ShowcaseSet.BadText) return BadText($"A picture needs an \"alt_fa\" and an \"alt_en\" of 1 to {limits.ShowcaseTextMaxLength} characters.");
        await audit.RecordAsync(AdminFilter.UserId(http), "showcase.edit", BotTarget(botId), "pictures", http.RequestAborted);
        return await ListedAsync(http, items, bots, options);
    }

    private static IResult BadPicture(AdminOptions limits) => AdminJson.Error(StatusCodes.Status400BadRequest, "bad_picture",
        $"Send at least one picture: a PNG, JPEG or WebP of at most {limits.ShowcasePictureMaxKb} KB and {limits.ShowcasePictureMaxSide} pixels a side.");

    private static IResult NotFound() => AdminJson.NotFound("showcase_not_found", "This entry is not in the showcase.");

    private static IResult BadMove() => AdminJson.BadRequest("""Send JSON like {"up": true}.""");

    private static IResult BadText(string message) => AdminJson.Error(StatusCodes.Status400BadRequest, "bad_showcase_text", message);

    private static string Way(bool up) => up ? "up" : "down";

    private static string ItemTarget(long id) => string.Create(CultureInfo.InvariantCulture, $"showcase {id}");

    private static string BotTarget(long botId) => string.Create(CultureInfo.InvariantCulture, $"bot {botId}");
}
