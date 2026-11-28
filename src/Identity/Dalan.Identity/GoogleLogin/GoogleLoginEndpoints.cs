using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dalan.Admin.Contracts;
using Dalan.Identity.Data;
using Dalan.Identity.GitHubLogin;
using Dalan.Identity.SecondFactor;
using Dalan.Identity.Sessions;
using Dalan.Identity.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.GoogleLogin;

/// <summary>
/// AUTH-54: login with Google, like GitHub (AUTH-27 to AUTH-29): start, come back, failures. Off until the admin sets
/// Identity:Google:ClientId and ClientSecret. A verified Google email of a known account is that account.
/// </summary>
internal static class GoogleLoginEndpoints
{
    /// <summary>Holds the state between the start and the way back. Lax: the way back is a navigation from google.com.</summary>
    public const string StateCookie = "__Host-dalan_google";

    public const string ByGoogle = SessionTokens.ByGoogle;

    public static void MapGoogleLogin(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/auth/google", Start);
        endpoints.MapGet("/api/auth/google/callback", CallbackAsync);
    }

    private static IResult Start(HttpContext http, IOptionsMonitor<IdentityOptions> options)
    {
        var google = options.CurrentValue.Google;
        if (!google.IsOn) return Results.NotFound();
        var state = GitHubLoginEndpoints.NewState();
        http.Response.Cookies.Append(StateCookie, state, Cookie(TimeSpan.FromSeconds(google.StateSeconds)));
        return Results.Redirect(QueryHelpers.AddQueryString(google.AuthUrl ?? "", new Dictionary<string, string?>
        {
            ["client_id"] = google.ClientId,
            ["redirect_uri"] = google.CallbackUrl,
            ["response_type"] = "code",
            ["scope"] = "openid email profile",
            ["state"] = state,
            ["prompt"] = "select_account",
        }));
    }

    private static async Task<IResult> CallbackAsync(
        HttpContext http,
        GoogleClient google,
        SessionTokens sessions,
        SecurityLog log,
        IAccessLog accessLog,
        IDbContextFactory<IdentityDb> dbFactory,
        IOptionsMonitor<IdentityOptions> options,
        UserAdmin users,
        TimeProvider time,
        SecondFactors factors)
    {
        if (!options.CurrentValue.Google.IsOn) return Results.NotFound();

        var expected = http.Request.Cookies[StateCookie];
        http.Response.Cookies.Delete(StateCookie, Cookie(lifetime: null));
        var query = http.Request.Query;
        if (!SameState(expected, query["state"])) return Fail(log, "google_state");
        if (!string.IsNullOrEmpty(query["error"])) return Fail(log, "google_denied");

        GoogleUser account;
        try
        {
            account = await google.GetUserAsync(query["code"].ToString(), http.RequestAborted);
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException
            || (exception is TaskCanceledException && !http.RequestAborted.IsCancellationRequested))
        {
            return Fail(log, "google_unavailable");
        }

        if (account.Email is not { } email) return Fail(log, "google_no_email");

        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var userId = await db.Users.Where(u => u.GoogleSub == account.Subject).Select(u => (long?)u.Id).FirstOrDefaultAsync(http.RequestAborted);
        // AUTH-53: a new account goes on to complete its sign-up.
        var isNew = userId is null && !await db.Users.AnyAsync(u => u.Email == email, http.RequestAborted);
        if (userId is null)
        {
            // The same verified email is the same person: a known user gets the Google id and keeps the name.
            var max = options.CurrentValue.MaxNameLength;
            var name = account.Name.Length == 0 ? "Google" : account.Name[..Math.Min(account.Name.Length, max)];
            var now = time.GetUtcNow();
            var ids = await db.Database.SqlQuery<long>($"""
                INSERT INTO identity.users (email, email_verified_at, google_sub, display_name, created_at)
                VALUES ({email}, {now}, {account.Subject}, {name}, {now})
                ON CONFLICT (email) DO UPDATE SET google_sub = COALESCE(identity.users.google_sub, EXCLUDED.google_sub)
                RETURNING id AS "Value"
                """).ToListAsync(http.RequestAborted);
            userId = ids[0];
        }

        if ((await users.GetAccessAsync(userId.Value, http.RequestAborted)).IsSuspended) return Fail(log, "suspended");
        await users.AutoApproveAsync(userId.Value, http.RequestAborted);

        // ADM-01: this door knows its caller, so it records the real address before the login.
        await accessLog.RecordAsync(
            AccessActor.User, userId.Value, http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        // SEC-15: an admin with the second factor on gives its code on the page, then POST /api/auth/totp makes the session.
        if (await factors.TicketIfNeededAsync(http, userId.Value, ByGoogle) is { } ticket)
            return Results.Redirect($"/?totp={Uri.EscapeDataString(ticket)}");

        await sessions.SignInAsync(http, userId.Value, ByGoogle);
        return Results.Redirect(isNew ? "/dashboard/profile?signup=1" : "/");
    }

    /// <summary>The callback is a page load, not a JSON call: the page shows the error (CLI-36).</summary>
    private static IResult Fail(SecurityLog log, string code)
    {
        log.LoginFailed(ByGoogle, code);
        return Results.Redirect($"/?login_error={code}");
    }

    private static bool SameState(string? expected, string? given) =>
        !string.IsNullOrEmpty(expected) && !string.IsNullOrEmpty(given)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(given));

    private static CookieOptions Cookie(TimeSpan? lifetime) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = lifetime,
    };
}
