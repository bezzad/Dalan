using System.Text.Json.Serialization;
using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Identity.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.OAuth;

/// <summary>AUTH-56: what the owner sends to make or change an app. <see cref="ClientType"/> only at creation (fixed after).</summary>
internal sealed record AppRequest(
    string? Name, string? Description, string? ClientType, string[]? RedirectUris, string[]? PostLogoutRedirectUris, string[]? Scopes);

/// <summary>
/// AUTH-56: an app in its owner's list, with both policies (AUTH-57, AUTH-58) and the phone switch (AUTH-61). The secret is
/// here only once: in the answer that made it.
/// </summary>
internal sealed record AppJson(
    string ClientId, string ClientType, string? Name, string? Description, string[] RedirectUris, string[] PostLogoutRedirectUris,
    string[] Scopes, string? Logo, DateTimeOffset CreatedAt, string AccountPolicy, string MethodPolicy, int? MaxAuthAge,
    bool PhoneAllowed, string IdTokenAlg, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Secret = null)
{
    public AppJson(ClientRow row, string? secret = null) : this(row.ClientId, row.ClientType, row.Name, row.Description,
        row.RedirectUris, row.PostLogoutRedirectUris, row.Allowed, row.HasLogo ? OAuthApps.LogoPath(row.ClientId) : null, row.CreatedAt,
        row.AccountPolicy, row.MethodPolicy, row.MaxAuthAge, row.PhoneAllowed, row.IdTokenAlg, secret)
    {
    }
}

internal sealed record AppsJson(IEnumerable<AppJson> Apps);

/// <summary>
/// AUTH-56: an approved builder (or an admin) registers, changes and deletes apps that are not Dalan sites. Only the owner
/// sees or changes an app; another person's app is "not found". Their policies use the same doors as a site client
/// (<c>/api/oauth/clients/{id}/rules</c>). Every call writes the access log (ADM-01), every change the audit log (ADM-09).
/// The logo is served by Dalan itself to the consent page (rule 7).
/// </summary>
internal static class AppEndpoints
{
    public static void MapOAuthApps(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/oauth/apps/{clientId}/logo", async (string clientId, HttpContext http, OAuthStore store) =>
        {
            if (await store.LogoAsync(clientId, http.RequestAborted) is not { } logo) return Results.NotFound();
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.CacheControl = "public, max-age=300";
            return Results.Bytes(logo.Logo, logo.LogoType);
        });

        var apps = endpoints.MapGroup("/api/oauth/apps").RequireAuthorization(AccessKeys.SessionOrKeyPolicy)
            .AddEndpointFilter(ClientEndpoints.RecordAccess);
        apps.MapGet("", async (HttpContext http, OAuthStore store) =>
            AuthJson.Ok(new AppsJson([.. (await store.AppsOfAsync(SessionTokens.UserId(http.User), http.RequestAborted)).Select(a => new AppJson(a))])));
        apps.MapGet("/{clientId}", async (string clientId, HttpContext http, OAuthStore store) =>
            await store.AppOfAsync(clientId, SessionTokens.UserId(http.User), http.RequestAborted) is { } app ? AuthJson.Ok(new AppJson(app)) : NotYours());
        apps.MapPost("", async (HttpContext http, OAuthStore store, IUserDirectory users, IAuditLog audit, IOptionsMonitor<IdentityOptions> options) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if (!(await users.GetAccessAsync(userId, http.RequestAborted)).IsBuilder)
            {
                return AuthJson.Error(StatusCodes.Status403Forbidden, "not_builder",
                    "Only an approved builder can register an app. Ask for it on the My bots page.");
            }

            var request = await AuthJson.ReadAsync<AppRequest>(http);
            if (request?.ClientType is not (OAuthApps.Confidential or OAuthApps.Public))
                return AuthJson.BadRequest("invalid_client_type", "client_type must be \"confidential\" (a server with a secret) or \"public\".");
            if (Fields(request, options.CurrentValue) is not { } fields) return Refusal(request, options.CurrentValue);

            var max = options.CurrentValue.OAuthAppsPerOwner;
            if (await store.CreateAppAsync(userId, fields, request.ClientType == OAuthApps.Public, max, http.RequestAborted) is not { } made)
                return AuthJson.Error(StatusCodes.Status409Conflict, "too_many_apps", $"One person may have {max} apps. Delete one first.");

            await audit.RecordAsync(userId, "oauth.app.create", $"app {made.ClientId}", $"{request.ClientType} {fields.Name}", http.RequestAborted);
            var app = await store.FindClientAsync(made.ClientId, http.RequestAborted);
            return Results.Json(new AppJson(app!, made.Secret), AuthJson.Options, statusCode: StatusCodes.Status201Created);
        });
        apps.MapPut("/{clientId}", async (string clientId, HttpContext http, OAuthStore store, IAuditLog audit, IOptionsMonitor<IdentityOptions> options) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if (await store.AppOfAsync(clientId, userId, http.RequestAborted) is not { } app) return NotYours();
            var request = await AuthJson.ReadAsync<AppRequest>(http);
            if (request is null) return AuthJson.BadRequest("bad_request", "Send the app's name, addresses and scopes.");
            if (request.ClientType is not null && request.ClientType != app.ClientType)
                return AuthJson.BadRequest("client_type_fixed", "The type of an app is set when it is made. Make a new app for the other type.");
            if (Fields(request, options.CurrentValue) is not { } fields) return Refusal(request, options.CurrentValue);
            if (!await store.EditAppAsync(clientId, userId, fields, http.RequestAborted)) return NotYours();

            await audit.RecordAsync(userId, "oauth.app.edit", $"app {clientId}", fields.Name, http.RequestAborted);
            return AuthJson.Ok(new AppJson((await store.FindClientAsync(clientId, http.RequestAborted))!));
        });
        apps.MapPost("/{clientId}/secret", async (string clientId, HttpContext http, OAuthStore store, IAuditLog audit) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if (await store.AppOfAsync(clientId, userId, http.RequestAborted) is not { } app) return NotYours();
            if (app.IsPublic) return AuthJson.BadRequest("public_client", "A public app has no secret. It proves itself with PKCE only.");
            if (await store.NewSecretAsync(clientId, userId, http.RequestAborted) is not { } secret) return NotYours();

            await audit.RecordAsync(userId, "oauth.secret", $"app {clientId}", null, http.RequestAborted);
            return AuthJson.Ok(new AppJson((await store.FindClientAsync(clientId, http.RequestAborted))!, secret));
        });
        apps.MapPut("/{clientId}/logo", async (string clientId, HttpContext http, OAuthStore store, IAuditLog audit, IOptionsMonitor<IdentityOptions> options) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if (await store.AppOfAsync(clientId, userId, http.RequestAborted) is null) return NotYours();
            var maxBytes = options.CurrentValue.OAuthAppLogoKb * 1024;
            var (bytes, tooBig) = await ReadAsync(http.Request.Body, maxBytes, http.RequestAborted);
            if (tooBig) return AuthJson.BadRequest("logo_too_big", $"The logo must be {options.CurrentValue.OAuthAppLogoKb} KB or less.");
            if (OAuthApps.LogoType(bytes) is not { } type)
                return AuthJson.BadRequest("invalid_logo", "Send the logo as the body: a PNG, JPEG or WebP picture.");
            if (!await store.SetLogoAsync(clientId, userId, new LogoRow(bytes, type), http.RequestAborted)) return NotYours();

            await audit.RecordAsync(userId, "oauth.app.logo", $"app {clientId}", type, http.RequestAborted);
            return AuthJson.Ok(new AppJson((await store.FindClientAsync(clientId, http.RequestAborted))!));
        });
        apps.MapDelete("/{clientId}/logo", async (string clientId, HttpContext http, OAuthStore store, IAuditLog audit) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if (!await store.SetLogoAsync(clientId, userId, null, http.RequestAborted)) return NotYours();
            await audit.RecordAsync(userId, "oauth.app.logo", $"app {clientId}", "removed", http.RequestAborted);
            return AuthJson.Ok(new AppJson((await store.FindClientAsync(clientId, http.RequestAborted))!));
        });
        apps.MapDelete("/{clientId}", async (string clientId, HttpContext http, OAuthStore store, IAuditLog audit) =>
        {
            var userId = SessionTokens.UserId(http.User);
            if (!await store.DeleteAppAsync(clientId, userId, http.RequestAborted)) return NotYours();
            await audit.RecordAsync(userId, "oauth.app.delete", $"app {clientId}", null, http.RequestAborted);
            return Results.NoContent();
        });
    }

    /// <summary>AUTH-56: the checked fields, or null when one is wrong (<see cref="Refusal"/> says which). openid is always allowed.</summary>
    private static AppFields? Fields(AppRequest request, IdentityOptions options) => Refusal(request, options) is null
        ? new AppFields(request.Name!.Trim(), string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            [.. request.RedirectUris!.Distinct(StringComparer.Ordinal)],
            [.. (request.PostLogoutRedirectUris ?? []).Distinct(StringComparer.Ordinal)],
            [.. Scopes.All.Where(scope => scope == Scopes.OpenId || (request.Scopes ?? []).Contains(scope))])
        : null;

    private static IResult? Refusal(AppRequest request, IdentityOptions options)
    {
        var name = request.Name?.Trim() ?? "";
        if (name.Length == 0 || name.Length > options.OAuthAppNameLength || name.Any(char.IsControl))
            return AuthJson.BadRequest("invalid_name", $"The name must be 1 to {options.OAuthAppNameLength} characters.");
        var description = request.Description?.Trim() ?? "";
        if (description.Length > options.OAuthAppDescriptionLength || description.Any(c => char.IsControl(c) && c != '\n'))
            return AuthJson.BadRequest("invalid_description", $"The description must be at most {options.OAuthAppDescriptionLength} characters.");
        var max = options.OAuthAppAddresses;
        if ((request.RedirectUris?.Length ?? 0) > max || (request.PostLogoutRedirectUris?.Length ?? 0) > max)
            return AuthJson.BadRequest("too_many_addresses", $"An app may have {max} return addresses and {max} logout addresses.");
        if (request.RedirectUris is not { Length: > 0 } redirects)
            return AuthJson.BadRequest("invalid_redirect_uri", "Give one callback URL at least, for example https://app.example/auth/callback.");
        // AUTH-74: the refusal names the address and the rule, so the owner knows what to change.
        if (redirects.FirstOrDefault(address => !OAuthApps.IsValidAddress(address)) is { } badReturn)
            return AuthJson.BadRequest("invalid_redirect_uri", $"Callback URL \"{badReturn}\": {OAuthApps.AddressRule}");
        if ((request.PostLogoutRedirectUris ?? []).FirstOrDefault(address => !OAuthApps.IsValidAddress(address)) is { } badLogout)
            return AuthJson.BadRequest("invalid_post_logout_redirect_uri", $"Logout URL \"{badLogout}\": {OAuthApps.AddressRule}");

        return (request.Scopes ?? []).All(Scopes.All.Contains) ? null
            : AuthJson.BadRequest("invalid_scope", $"The scopes must be some of {string.Join(", ", Scopes.All)}.");
    }

    /// <summary>The body up to <paramref name="maxBytes"/>; too big is said without reading the rest.</summary>
    private static async Task<(byte[] Bytes, bool TooBig)> ReadAsync(Stream body, int maxBytes, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes) return ([], true);
            buffer.Write(chunk, 0, read);
        }

        return (buffer.ToArray(), false);
    }

    private static IResult NotYours() => AuthJson.Error(StatusCodes.Status404NotFound, "app_not_found",
        "You have no app with this client id. Register it in My apps first.");
}
