using Dalan.Relay.Builder;
using Dalan.Relay.ClientApi;
using Dalan.Relay.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Relay.ButtonIcons;

internal static class ButtonIconEndpoints
{
    public static void MapButtonIcons(this RouteGroupBuilder builder)
    {
        var group = builder.MapGroup("/bots/{botId:long}/button-icons");
        group.MapGet("", (long botId, HttpContext http, ButtonIconStore store) =>
            BuilderEndpoints.Answer(store.ListAsync(ClientApiFilter.UserId(http), botId, true, http.RequestAborted)));
        group.MapPut("/{name}", UploadAsync);
        group.MapPatch("/{name}", PatchAsync);
        group.MapDelete("/{name}", (long botId, string name, HttpContext http, ButtonIconStore store) =>
            BuilderEndpoints.Answer(store.ChangeAsync(ClientApiFilter.UserId(http), botId, name, null, null, false, http.RequestAborted)));
    }

    public static Task<IResult> ChatAsync(long botId, HttpContext http, ButtonIconStore store) =>
        BuilderEndpoints.Answer(store.ListAsync(ClientApiFilter.UserId(http), botId, false, http.RequestAborted));

    private static async Task<IResult> PatchAsync(long botId, string name, HttpContext http, ButtonIconStore store)
    {
        var patch = await ApiJson.ReadAsync<IconPatch>(http);
        if (patch is null or { Name: null, Tint: null }) return ApiJson.BadRequest("Give a new name, tint, or both.");
        return await BuilderEndpoints.Answer(store.ChangeAsync(ClientApiFilter.UserId(http), botId, name, patch, null, false, http.RequestAborted));
    }

    private static async Task<IResult> UploadAsync(long botId, string name, HttpContext http, ButtonIconStore store,
        IconConverter converter, IOptionsMonitor<RelayOptions> options)
    {
        var user = ClientApiFilter.UserId(http);
        var cancel = http.RequestAborted;
        var request = http.Request;
        var replace = false;
        var tint = true;
        if ((request.Query.TryGetValue("replace", out var r) && !bool.TryParse(r, out replace))
            || (request.Query.TryGetValue("tint", out var t) && !bool.TryParse(t, out tint)))
            return ApiJson.BadRequest("Use true or false for replace and tint.");

        if (await store.BeforeUploadAsync(user, botId, name, replace, cancel) is { } error)
            return Results.Json(error.Body, ApiJson.Options, statusCode: error.Status);
        var limits = options.CurrentValue;
        if (converter.CheckUpload(user, limits.ButtonIconUploadsPerHour) is { } wait) return ApiJson.TooManyRequests(http, wait);
        var max = limits.MaxButtonIconKb * 1024;
        if (request.ContentLength > max || await ReadAsync(request.Body, max, cancel) is not { } bytes)
            return ApiJson.Error(400, "icon_too_big", $"Send at most {limits.MaxButtonIconKb} KB.");
        try
        {
            var picture = await converter.DrawAsync(bytes, limits, cancel);
            return await BuilderEndpoints.Answer(store.ChangeAsync(user, botId, name,
                new IconPatch(null, request.Query.ContainsKey("tint") ? tint : null), picture, replace, cancel));
        }
        catch (IconException e)
        {
            return ApiJson.Error(e.Code == "icon_converter_unavailable" ? 503 : 400, e.Code, e.Message);
        }
    }

    internal static async Task<byte[]?> ReadAsync(Stream input, int max, CancellationToken cancel)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        while (buffer.Length <= max)
        {
            var count = await input.ReadAsync(chunk.AsMemory(0, Math.Min(chunk.Length, max + 1 - (int)buffer.Length)), cancel);
            if (count == 0) return buffer.ToArray();
            buffer.Write(chunk, 0, count);
        }
        return null;
    }

    public static async Task<IResult> PictureAsync(long botId, string key, HttpContext http, IDbContextFactory<RelayDb> factory)
    {
        var headers = http.Response.Headers;
        headers.CacheControl = "no-store";
        if (key.Length != 22) return Results.NotFound();
        await using var db = await factory.CreateDbContextAsync(http.RequestAborted);
        var image = await db.Database.SqlQuery<byte[]>($"""
            SELECT i.image AS "Value" FROM relay.button_icons i JOIN relay.bots b ON i.bot_id = b.id
            WHERE i.bot_id = {botId} AND i.key = {key} AND b.suspended_at IS NULL AND b.deleted_at IS NULL
            """).SingleOrDefaultAsync(http.RequestAborted);
        if (image is null) return Results.NotFound();
        headers.CacheControl = "private, max-age=31536000, immutable";
        headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        return Results.Bytes(image, "image/png");
    }
}
