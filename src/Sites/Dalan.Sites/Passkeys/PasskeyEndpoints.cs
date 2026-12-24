using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Sites.Contracts;
using Dalan.Sites.MySites;
using Dalan.Sites.Names;
using Dalan.Sites.Tunnel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Dalan.Sites.Passkeys;

internal sealed record LinkRequest(string? Site, string? Proof = null);

/// <summary>SITE-62: lock the site to this computer: its proof and its tunnel token.</summary>
internal sealed record LockRequest(string? Site, string? Proof, string? Tunnel);

internal sealed record PasskeyJson(long Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);

internal sealed record PasskeysJson(IEnumerable<PasskeyJson> Passkeys);

internal sealed record RemovedJson(int Removed);

/// <summary>SITE-75: a one-time link in one language, with its QR.</summary>
internal sealed record DeviceLinkJson(string Url, string Svg);

/// <summary>SITE-63: one of the owner's devices as the console's Settings > Devices shows it.</summary>
internal sealed record SiteDeviceJson(long Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt, bool Current);

internal sealed record SiteDevicesJson(IEnumerable<SiteDeviceJson> Devices);

/// <summary>SITE-31, SITE-33: the owner's passkey links and passkeys, with a session or an access key (the CLI, AGT-19).</summary>
internal static class PasskeyEndpoints
{
    public static void MapPasskeys(this IEndpointRouteBuilder endpoints)
    {
        var passkeys = endpoints.MapGroup("/api/sites/passkeys").RequireAuthorization(AccessKeys.SessionOrKeyPolicy)
            .AddEndpointFilter<BuilderOnly>();

        passkeys.MapPost("/links", async (HttpContext http, IPasskeyLinks links) =>
        {
            var asked = await SitesJson.ReadAsync<LinkRequest>(http);
            var (link, error) = await links.CreateAsync(TunnelEndpoints.UserId(http), asked?.Site, asked?.Proof, http.RequestAborted);
            return error switch
            {
                PasskeyLinkError.None => Results.Json(link, SitesJson.Options, statusCode: StatusCodes.Status201Created),
                PasskeyLinkError.SitesOff => SitesJson.Error(StatusCodes.Status503ServiceUnavailable, "sites_off", "Sites are not turned on in this server yet."),
                PasskeyLinkError.NoSite => SitesJson.Error(StatusCodes.Status409Conflict, "no_site", "You have no site yet. Run first: dalan http <port> --name <name>"),
                PasskeyLinkError.ProofRequired => ProofRequired(),
                _ => SitesJson.Error(StatusCodes.Status404NotFound, "site_not_found", "You have no site with this name."),
            };
        });

        // SITE-62: "dalan console setup" locks the console to its computer (AGT-35).
        endpoints.MapPost("/api/sites/console/lock", async (HttpContext http, SiteBook book, ConsoleLocks locks) =>
        {
            var asked = await SitesJson.ReadAsync<LockRequest>(http);
            if (asked is null || string.IsNullOrWhiteSpace(asked.Site) || !ConsoleLocks.Good(asked.Proof) || !ConsoleLocks.Good(asked.Tunnel))
                return SitesJson.Error(StatusCodes.Status400BadRequest, "bad_request", "Send {\"site\",\"proof\",\"tunnel\"}; proof and tunnel are 20 to 200 characters.");
            var userId = TunnelEndpoints.UserId(http);
            var site = (await book.ListAsync(userId, http.RequestAborted))
                .FirstOrDefault(s => string.Equals(s.Name, asked.Site.Trim(), StringComparison.OrdinalIgnoreCase));
            if (site is null) return SitesJson.Error(StatusCodes.Status404NotFound, "site_not_found", "You have no site with this name.");
            var answer = await locks.LockAsync(userId, site, asked.Proof!, asked.Tunnel!, PasskeyGate.Address(http), http.RequestAborted);
            return Results.Json(answer, SitesJson.Options, statusCode: answer.Locked ? StatusCodes.Status200OK : StatusCodes.Status202Accepted);
        }).RequireAuthorization(AccessKeys.SessionOrKeyPolicy).AddEndpointFilter<BuilderOnly>();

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

    /// <summary>SITE-60: the owner has a passkey or a lock, and the call has no proof of the computer.</summary>
    internal static IResult ProofRequired() => SitesJson.Error(StatusCodes.Status403Forbidden, "passkey_proof_required",
        "You already have a passkey. Add a device from a device that has it (Settings > Add a device), or run on the console's computer: dalan passkey link (it asks for sudo).");
}
