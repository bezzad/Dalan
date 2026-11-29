using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Sites.Contracts;
using Dalan.Sites.MySites;
using Dalan.Sites.Tunnel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Dalan.Sites.Passkeys;

internal sealed record LinkRequest(string? Site);

internal sealed record PasskeyJson(long Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);

internal sealed record PasskeysJson(IEnumerable<PasskeyJson> Passkeys);

internal sealed record RemovedJson(int Removed);

/// <summary>SITE-31, SITE-33: the owner's passkey links and passkeys, with a session or an access key (the CLI, AGT-19).</summary>
internal static class PasskeyEndpoints
{
    public static void MapPasskeys(this IEndpointRouteBuilder endpoints)
    {
        var passkeys = endpoints.MapGroup("/api/sites/passkeys").RequireAuthorization(AccessKeys.SessionOrKeyPolicy)
            .AddEndpointFilter<BuilderOnly>();

        passkeys.MapPost("/links", async (HttpContext http, IPasskeyLinks links) =>
        {
            var site = (await SitesJson.ReadAsync<LinkRequest>(http))?.Site;
            var (link, error) = await links.CreateAsync(TunnelEndpoints.UserId(http), site, http.RequestAborted);
            return error switch
            {
                PasskeyLinkError.None => Results.Json(link, SitesJson.Options, statusCode: StatusCodes.Status201Created),
                PasskeyLinkError.SitesOff => SitesJson.Error(StatusCodes.Status503ServiceUnavailable, "sites_off", "Sites are not turned on in this server yet."),
                PasskeyLinkError.NoSite => SitesJson.Error(StatusCodes.Status409Conflict, "no_site", "You have no site yet. Run first: dalan http <port> --name <name>"),
                _ => SitesJson.Error(StatusCodes.Status404NotFound, "site_not_found", "You have no site with this name."),
            };
        });

        passkeys.MapGet("", async (HttpContext http, PasskeyStore store) =>
            SitesJson.Ok(new PasskeysJson((await store.ListAsync(TunnelEndpoints.UserId(http), http.RequestAborted))
                .Select(p => new PasskeyJson(p.Id, p.Name, p.CreatedAt, p.LastUsedAt)))));

        passkeys.MapDelete("", async (HttpContext http, PasskeyStore store, IAuditLog audit) =>
        {
            var userId = TunnelEndpoints.UserId(http);
            var removed = await store.DeleteAsync(userId, passkeyId: null, http.RequestAborted);
            await audit.RecordAsync(userId, "site.passkey.revoke_all", $"user {userId}", $"{removed} passkey(s)", http.RequestAborted);
            return SitesJson.Ok(new RemovedJson(removed));
        });

        passkeys.MapDelete("/{passkeyId:long}", async (long passkeyId, HttpContext http, PasskeyStore store, IAuditLog audit) =>
        {
            var userId = TunnelEndpoints.UserId(http);
            if (await store.DeleteAsync(userId, passkeyId, http.RequestAborted) == 0)
                return SitesJson.Error(StatusCodes.Status404NotFound, "passkey_not_found", "You have no passkey with this id.");
            await audit.RecordAsync(userId, "site.passkey.revoke", $"passkey {passkeyId}", null, http.RequestAborted);
            return Results.NoContent();
        });
    }
}
