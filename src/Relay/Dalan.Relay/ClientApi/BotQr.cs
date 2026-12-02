using Dalan.Relay.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QRCoder;

namespace Dalan.Relay.ClientApi;

/// <summary>REL-60: the QR code of a bot's link (`{Admin:SiteUrl}/@username`), for the bot's details in the chat (CLI-115).</summary>
internal static class BotQr
{
    public static async Task<IResult> GetAsync(long botId, HttpContext http, IDbContextFactory<RelayDb> dbFactory, IConfiguration configuration)
    {
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var userId = ClientApiFilter.UserId(http);
        // REL-64: a private bot is only its builder's.
        var username = await db.Bots.Where(b => b.Id == botId && b.DeletedAt == null && (!b.Private || b.OwnerUserId == userId))
            .Select(b => b.Username).FirstOrDefaultAsync(http.RequestAborted);
        if (username is null) return ClientApiEndpoints.BotNotFound();

        http.Response.Headers.CacheControl = "private, max-age=3600";
        return Results.Text(Svg(Link(configuration["Admin:SiteUrl"] ?? "", username)), "image/svg+xml");
    }

    public static string Link(string siteUrl, string username) => $"{siteUrl.TrimEnd('/')}/@{username}";

    /// <summary>Made here: nothing is loaded from another host (rule 7). Black on white, so every camera reads it in both themes.</summary>
    private static string Svg(string text)
    {
        using var data = QRCodeGenerator.GenerateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new SvgQRCode(data).GetGraphic(4, "#000000", "#ffffff", true, SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
