using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Dalan.Admin.Contracts;
using Dalan.Identity.Contracts;
using Dalan.Notification.Contracts;
using Dalan.Sites.Login;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Passkeys;

/// <summary>The owner's passkey session on one site (SITE-32). Times are Unix milliseconds. <see cref="Name"/>: the owner's name (SITE-37).</summary>
internal sealed record PasskeyTicket(string Site, long Passkey, long Owner, long CheckedAt, long Expires, string? Name = null);

/// <summary>What waits in the state cookie between the challenge and the signed answer (SITE-30).</summary>
internal sealed record CeremonyTicket(string Site, string Kind, string Challenge, long Expires);

/// <summary>
/// SITE-29 to SITE-36: the passkey gate of a site in mode passkey, and the passkey paths under "/.dalan/passkey" of every site
/// host. WebAuthn by Fido2NetLib; the relying party is the sites domain, the origin is exactly the site's own address.
/// </summary>
internal sealed partial class PasskeyGate(
    IDataProtectionProvider protection, PasskeyStore store, SiteLogins logins, PasskeyLimit limit, IUserDirectory users,
    IProxyLogin proxyLogin, IAuditLog audit, IAccessLog access, LoginGate loginGate, IInbox inbox, IOptionsMonitor<SitesOptions> options,
    TimeProvider time, ILogger<PasskeyGate> logger, ConsoleLocks locks, BotPasskeyChecks botChecks)
{
    public const string Cookie = "__Host-dalan_passkey";
    public const string StateCookie = "__Host-dalan_passkey_state";

    /// <summary>SITE-54: this browser used a passkey on this host. Only a hint for the first page; it opens nothing.</summary>
    public const string DeviceCookie = "__Host-dalan_passkey_device";
    public const string PagePath = "/.dalan/passkey";

    /// <summary>SITE-61: the device page.</summary>
    public const string DevicePath = PagePath + "/device";

    /// <summary>SITE-65: the page of a bot's passkey check (REL-69).</summary>
    public const string BotPath = PagePath + "/bot";

    private static readonly IReadOnlyList<PubKeyCredParam> Algorithms = [PubKeyCredParam.ES256, PubKeyCredParam.RS256];

    private readonly IDataProtector _session = protection.CreateProtector("Sites.Passkey");
    private readonly IDataProtector _state = protection.CreateProtector("Sites.PasskeyState");

    /// <summary>
    /// SITE-29, SITE-35, SITE-36: the owner's session when the request may go to the site. Else null, and the answer is written:
    /// 403 for another origin, a redirect to the passkey page for a page load, 401 for anything else.
    /// </summary>
    public async Task<PasskeyTicket?> AllowAsync(HttpContext http, string site, SiteLogin login)
    {
        var request = http.Request;
        var upgrade = request.Headers.Upgrade.Count > 0;
        if (ForeignOrigin(http, site, upgrade))
        {
            await PageAsync(http, StatusCodes.Status403Forbidden, "cross_origin");
            return null;
        }

        var ticket = Read(http, site, login.OwnerUserId);
        var path = request.Path.Value ?? "/";
        var fresh = ticket is not null && IsFreshPath(path, login.FreshPaths);
        var stale = fresh && ticket!.CheckedAt <= time.GetUtcNow().AddMinutes(-options.CurrentValue.PasskeyFreshMinutes).ToUnixTimeMilliseconds();
        if (ticket is not null && !stale) return ticket;

        if ((HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)) && !upgrade)
        {
            var back = path.StartsWith("//", StringComparison.Ordinal) || path.StartsWith("/\\", StringComparison.Ordinal)
                ? "/"
                : path + request.QueryString;
            http.Response.Headers.CacheControl = "no-store";
            http.Response.Redirect($"{PagePath}?r={Uri.EscapeDataString(back)}{(stale ? "&fresh=1" : "")}");
            return null;
        }

        await PageAsync(http, StatusCodes.Status401Unauthorized, stale ? "fresh_passkey_required" : "passkey_required");
        return null;
    }

    /// <summary>
    /// SITE-37: who the site gets for a passkey visit: the owner's id for this site (the same as Dalan's login gives it), the
    /// owner's name and the time of the passkey check.
    /// </summary>
    public LoginTicket Visitor(string site, PasskeyTicket ticket) =>
        new(site, proxyLogin.SubjectOf(site, ticket.Owner), ticket.Name ?? "", ticket.Expires, ticket.CheckedAt);

    /// <summary>SITE-36: the path is one of the fresh paths or under one.</summary>
    public static bool IsFreshPath(string path, string[] freshPaths) => freshPaths.Any(fresh =>
    {
        var root = fresh.TrimEnd('/');
        return root.Length == 0 || path == root || path.StartsWith(root + "/", StringComparison.Ordinal);
    });

    /// <summary>SITE-36: fresh paths as the owner sends them: each starts with "/", at most 20 of at most 200 characters.</summary>
    public static string[]? CleanFreshPaths(string[]? paths)
    {
        if (paths is null) return [];
        if (paths.Length > 20) return null;
        var clean = new List<string>();
        foreach (var path in paths)
        {
            var value = path?.Trim() ?? "";
            if (value.Length is 0 or > 200 || value[0] != '/' || value.Any(char.IsWhiteSpace) || value.Contains('?') || value.Contains('#'))
                return null;
            if (!clean.Contains(value)) clean.Add(value);
        }

        return [.. clean];
    }

    /// <summary>SITE-30, SITE-31: "/.dalan/passkey" and below. <paramref name="rest"/> is the path after it.</summary>
    public async Task HandleAsync(HttpContext http, string site, PathString rest)
    {
        var method = http.Request.Method;
        var mode = logins.Of(site);
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method))
        {
            // SITE-75: before any answer, also a redirect, so the language goes along.
            PageLanguage.Keep(http, options.CurrentValue.PasskeyDeviceDays);
            // The login page only where it is the gate; the page to add a passkey on any site of the owner's.
            var page = !rest.HasValue || rest == "/";
            var passkeySite = mode?.Mode == LoginMode.Passkey;
            // SITE-75: Dalan's "Open console": the language is kept, and the site opens; a browser with a session is asked nothing.
            if (rest == "/open")
            {
                http.Response.Headers.CacheControl = "no-store";
                http.Response.Redirect("/");
            }
            else if (rest == "/register") await OwnPageAsync(http, site, PasskeyPage.Register, passkeySite);
            // SITE-55: every browser first tries the passkey it may have; the mark (SITE-54) only decides what a failure shows.
            else if (page && passkeySite)
                await OwnPageAsync(http, site, PasskeyPage.Login, canAdd: !await locks.NeedsProofAsync(mode!.OwnerUserId, http.RequestAborted));
            // SITE-39, SITE-60: Dalan's login adds only an owner's first device; only the owner comes back.
            else if (rest == "/add" && passkeySite)
            {
                if (await locks.NeedsProofAsync(mode!.OwnerUserId, http.RequestAborted))
                {
                    await audit.RecordAsync(mode.OwnerUserId, "site.passkey.link_refused", $"site {site}", $"address {Address(http)}; add this device", http.RequestAborted);
                    await PageAsync(http, StatusCodes.Status403Forbidden, "passkey_proof_required");
                }
                else loginGate.Challenge(http, site, LoginGate.AddPasskey, LoginGate.LocalPath(http.Request.Query["r"].ToString()));
            }
            // SITE-61: only for a browser logged in with the owner's passkey; else the login first, then back here.
            else if (rest == "/device" && passkeySite)
            {
                if (Read(http, site, mode!.OwnerUserId) is null)
                {
                    http.Response.Headers.CacheControl = "no-store";
                    http.Response.Redirect($"{PagePath}?r={Uri.EscapeDataString(DevicePath)}");
                }
                else await OwnPageAsync(http, site, PasskeyPage.Device);
            }
            // SITE-65: a bot's passkey check; the page itself logs in first when this browser has no passkey session.
            else if (rest == "/bot" && passkeySite) await OwnPageAsync(http, site, PasskeyPage.Bot);
            // SITE-63: the owner's devices, for the console's Settings > Devices; JSON with no CORS, so only this site reads it.
            else if (rest == "/devices" && passkeySite)
            {
                http.Response.Headers.CacheControl = "no-store";
                await Json(http, await DevicesAsync(http, site, mode!));
            }
            else await PageAsync(http, StatusCodes.Status404NotFound, "site_not_found");
            return;
        }

        if (!HttpMethods.IsPost(method))
        {
            await PageAsync(http, StatusCodes.Status405MethodNotAllowed, "site_not_found");
            return;
        }

        http.Response.Headers.CacheControl = "no-store";
        if (ForeignOrigin(http, site, upgrade: false))
        {
            await Json(http, SitesJson.Error(StatusCodes.Status403Forbidden, "cross_origin", "Call this only from the site's own page."));
            return;
        }

        // SITE-34: counted before anything is read.
        if (!limit.TryEnter(http.Connection.RemoteIpAddress))
        {
            Log.Limited(logger, site, Address(http));
            await Json(http, SitesJson.Error(StatusCodes.Status429TooManyRequests, "too_many_attempts", "Too many passkey tries. Wait a minute."));
            return;
        }

        var body = await ReadAsync(http);
        var result = rest.Value switch
        {
            "/login/options" when mode?.Mode == LoginMode.Passkey => await LoginOptionsAsync(http, site, mode),
            "/login" when mode?.Mode == LoginMode.Passkey => await LoginAsync(http, site, mode, body),
            "/register/options" => await RegisterOptionsAsync(http, site, body),
            "/register" => await RegisterAsync(http, site, body),
            "/device" when mode?.Mode == LoginMode.Passkey => await DeviceLinkAsync(http, site, mode, body),
            "/approve" when mode?.Mode == LoginMode.Passkey => await ApproveAsync(http, site, mode, body),
            "/revoke" when mode?.Mode == LoginMode.Passkey => await RevokeAsync(http, site, mode, body),
            "/bot" when mode?.Mode == LoginMode.Passkey => await BotCheckAsync(http, site, mode, body),
            _ => SitesJson.Error(StatusCodes.Status404NotFound, "site_not_found", "No such passkey call here."),
        };
        await Json(http, result);
    }

    private async Task<IResult> LoginOptionsAsync(HttpContext http, string site, SiteLogin login)
    {
        var keys = await store.ListAsync(login.OwnerUserId, http.RequestAborted);
        if (keys.Count == 0) return SitesJson.Error(StatusCodes.Status409Conflict, "no_passkey", "The owner has no passkey yet. Tap \"Add this device\".");
        var challenge = RandomNumberGenerator.GetBytes(32);
        StartCeremony(http, site, PasskeyPage.Login, challenge);
        return Raw(LoginOptions(site, keys, challenge).ToJson());
    }

    private async Task<IResult> LoginAsync(HttpContext http, string site, SiteLogin login, JsonElement? body)
    {
        var challenge = EndCeremony(http, site, PasskeyPage.Login);
        var raw = Parse<AuthenticatorAssertionRawResponse>(body);
        var keys = await store.ListAsync(login.OwnerUserId, http.RequestAborted);
        var key = raw?.RawId is { } id ? keys.FirstOrDefault(k => k.CredentialId.AsSpan().SequenceEqual(id)) : null;
        string? reason = challenge is null ? "no_or_old_challenge" : raw is null ? "bad_body" : key is null ? "unknown_passkey" : null;
        if (reason is null)
        {
            try
            {
                var verified = await Fido(site).MakeAssertionAsync(new MakeAssertionParams
                {
                    AssertionResponse = raw!,
                    OriginalOptions = LoginOptions(site, keys, challenge!),
                    StoredPublicKey = key!.PublicKey,
                    StoredSignatureCounter = (uint)key.SignCount,
                    IsUserHandleOwnerOfCredentialIdCallback = (owner, _) => Task.FromResult(
                        owner.UserHandle.AsSpan().SequenceEqual(key.UserHandle) && owner.CredentialId.AsSpan().SequenceEqual(key.CredentialId)),
                }, http.RequestAborted);
                await store.UsedAsync(key.Id, verified.SignCount, http.RequestAborted);
            }
            catch (Exception exception) when (exception is Fido2VerificationException or ArgumentException or FormatException
                or InvalidOperationException or CryptographicException or NotSupportedException)
            {
                reason = exception is Fido2VerificationException ? exception.Message : exception.GetType().Name;
            }
        }

        var address = Address(http);
        if (reason is not null)
        {
            Log.LoginFailed(logger, site, address, reason);
            await audit.RecordAsync(login.OwnerUserId, "site.passkey.login_failed", $"site {site}", $"address {address}; {reason}", http.RequestAborted);
            return SitesJson.Error(StatusCodes.Status400BadRequest, "passkey_failed", "The passkey could not be checked. Try again.");
        }

        await SetSessionAsync(http, site, key!.Id, login.OwnerUserId);
        Log.LoggedIn(logger, site, address, key.Id);
        await access.RecordAsync(AccessActor.User, login.OwnerUserId, http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        await audit.RecordAsync(login.OwnerUserId, "site.passkey.login", $"site {site}",
            string.Create(CultureInfo.InvariantCulture, $"address {address}; passkey {key.Id}"), http.RequestAborted);
        return SitesJson.Ok(new { next = Back(body) });
    }

    private async Task<IResult> RegisterOptionsAsync(HttpContext http, string site, JsonElement? body)
    {
        var link = await LinkAsync(http, site, body);
        if (link is null)
        {
            await RegisterFailedAsync(http, site, "link_used_or_expired");
            return LinkFailed();
        }

        var challenge = RandomNumberGenerator.GetBytes(32);
        StartCeremony(http, site, PasskeyPage.Register, challenge);
        var keys = await store.ListAsync(link.OwnerUserId, http.RequestAborted);
        var handle = await store.UserHandleAsync(link.OwnerUserId, http.RequestAborted);
        var name = (await users.FindAsync(link.OwnerUserId, http.RequestAborted))?.DisplayName ?? "Dalan";
        return Raw(RegisterOptions(site, handle, name, keys, challenge).ToJson());
    }

    private async Task<IResult> RegisterAsync(HttpContext http, string site, JsonElement? body)
    {
        var challenge = EndCeremony(http, site, PasskeyPage.Register);
        var token = Text(body, "token");
        var link = await LinkAsync(http, site, body);
        var raw = Parse<AuthenticatorAttestationRawResponse>(body);
        if (link is null || token is null)
        {
            await RegisterFailedAsync(http, site, "link_used_or_expired");
            return LinkFailed();
        }

        string? reason = challenge is null ? "no_or_old_challenge" : raw is null ? "bad_body" : null;
        RegisteredPublicKeyCredential? made = null;
        var keys = await store.ListAsync(link.OwnerUserId, http.RequestAborted);
        var handle = await store.UserHandleAsync(link.OwnerUserId, http.RequestAborted);
        if (reason is null)
        {
            try
            {
                var name = (await users.FindAsync(link.OwnerUserId, http.RequestAborted))?.DisplayName ?? "Dalan";
                made = await Fido(site).MakeNewCredentialAsync(new MakeNewCredentialParams
                {
                    AttestationResponse = raw!,
                    OriginalOptions = RegisterOptions(site, handle, name, keys, challenge!),
                    IsCredentialIdUniqueToUserCallback = (unique, _) =>
                        Task.FromResult(!keys.Any(k => k.CredentialId.AsSpan().SequenceEqual(unique.CredentialId))),
                }, http.RequestAborted);
            }
            catch (Exception exception) when (exception is Fido2VerificationException or ArgumentException or FormatException
                or InvalidOperationException or CryptographicException or NotSupportedException)
            {
                reason = exception is Fido2VerificationException ? exception.Message : exception.GetType().Name;
            }
        }

        if (reason is not null || made is null)
        {
            await RegisterFailedAsync(http, site, reason ?? "not_verified", link.OwnerUserId);
            return SitesJson.Error(StatusCodes.Status400BadRequest, "passkey_failed", "The passkey could not be checked. Try again.");
        }

        var label = Text(body, "name")?.Trim() is { Length: > 0 } given ? given[..Math.Min(given.Length, 60)] : "Passkey";
        var id = await store.AddAsync(token, link.OwnerUserId, made.Id, made.PublicKey, handle, made.SignCount, label, http.RequestAborted);
        if (id is null)
        {
            await RegisterFailedAsync(http, site, "link_used_or_expired", link.OwnerUserId);
            return LinkFailed();
        }

        await SetSessionAsync(http, site, id.Value, link.OwnerUserId);
        var address = Address(http);
        Log.Registered(logger, site, address, id.Value);
        await access.RecordAsync(AccessActor.User, link.OwnerUserId, http.Connection.RemoteIpAddress, http.Connection.RemotePort, http.RequestAborted);
        await audit.RecordAsync(link.OwnerUserId, "site.passkey.register", $"site {site}",
            string.Create(CultureInfo.InvariantCulture, $"address {address}; passkey {id.Value}; {label}"), http.RequestAborted);
        await TellOwnerAsync(link.OwnerUserId, site, label, address, http.RequestAborted);
        return SitesJson.Ok(new { next = Back(body) });
    }

    /// <summary>SITE-61: a QR of a new one-time link for a browser logged in with the owner's passkey.</summary>
    private async Task<IResult> DeviceLinkAsync(HttpContext http, string site, SiteLogin login, JsonElement? body)
    {
        if (Read(http, site, login.OwnerUserId) is null)
            return SitesJson.Error(StatusCodes.Status401Unauthorized, "passkey_required", "Log in with your passkey first.");
        var settings = options.CurrentValue;
        var token = await store.NewLinkAsync(login.OwnerUserId, site, http.RequestAborted, settings.PasskeyQrMinutes);
        await audit.RecordAsync(login.OwnerUserId, "site.passkey.link", $"site {site}", $"address {Address(http)}; device page", http.RequestAborted);
        // SITE-75: the new device opens the link in the language of the page that shows it: the console says it, the device page has both.
        string Url(string? language) => $"{settings.UrlOf(site)}{PagePath}/register{(language is null ? "" : "?lang=" + language)}#{token}";
        DeviceLinkJson Link(string? language) => new(Url(language), PasskeyLinks.Svg(Url(language)));
        var link = Link(PageLanguage.Known(Text(body, "lang")) ?? PageLanguage.Kept(http));
        return SitesJson.Ok(new
        {
            url = link.Url, svg = link.Svg, links = new { fa = Link("fa"), en = Link("en") },
            expires_at = time.GetUtcNow().AddMinutes(settings.PasskeyQrMinutes),
        });
    }

    /// <summary>SITE-62: a browser logged in with the owner's passkey approves a computer by its code.</summary>
    private async Task<IResult> ApproveAsync(HttpContext http, string site, SiteLogin login, JsonElement? body)
    {
        if (Read(http, site, login.OwnerUserId) is null)
            return SitesJson.Error(StatusCodes.Status401Unauthorized, "passkey_required", "Log in with your passkey first.");
        var approved = await locks.ApproveAsync(login.OwnerUserId, Text(body, "code"), Address(http), http.RequestAborted);
        return approved is null
            ? SitesJson.Error(StatusCodes.Status400BadRequest, "code_not_found", "This code was not found, or it is too old.")
            : SitesJson.Ok(new { site = approved });
    }

    /// <summary>
    /// SITE-65: a bot's passkey check with the owner's passkey session on this site: the one session for the console and the bot.
    /// Answers Dalan's address with the one-time code; with no session the page logs in and comes back.
    /// </summary>
    private async Task<IResult> BotCheckAsync(HttpContext http, string site, SiteLogin login, JsonElement? body)
    {
        if (Read(http, site, login.OwnerUserId) is not { } ticket)
            return SitesJson.Error(StatusCodes.Status401Unauthorized, "passkey_required", "Log in with your passkey first.");
        var (url, error) = await botChecks.ConfirmAsync(site, login.OwnerUserId, Text(body, "token"), ticket.CheckedAt, Address(http), http.RequestAborted);
        return error switch
        {
            null => SitesJson.Ok(new { url }),
            "fresh_passkey_required" => SitesJson.Error(StatusCodes.Status401Unauthorized, "fresh_passkey_required", "Confirm with your passkey again."),
            _ => SitesJson.Error(StatusCodes.Status400BadRequest, "check_used_or_expired", "This check was used or is too old. Start it again in Dalan."),
        };
    }

    /// <summary>SITE-63: the owner's passkeys by name and time, and which one this browser uses; never a key or credential.</summary>
    private async Task<IResult> DevicesAsync(HttpContext http, string site, SiteLogin login)
    {
        if (Read(http, site, login.OwnerUserId) is not { } ticket)
            return SitesJson.Error(StatusCodes.Status401Unauthorized, "passkey_required", "Log in with your passkey first.");
        var keys = await store.ListAsync(login.OwnerUserId, http.RequestAborted);
        return SitesJson.Ok(new SiteDevicesJson([.. keys.Select(k => new SiteDeviceJson(k.Id, k.Name, k.CreatedAt, k.LastUsedAt, k.Id == ticket.Passkey))]));
    }

    /// <summary>SITE-63: removes another passkey of the owner's; the one of this browser stays, so the owner is never locked out here.</summary>
    private async Task<IResult> RevokeAsync(HttpContext http, string site, SiteLogin login, JsonElement? body)
    {
        if (Read(http, site, login.OwnerUserId) is not { } ticket)
            return SitesJson.Error(StatusCodes.Status401Unauthorized, "passkey_required", "Log in with your passkey first.");
        if (body is not { ValueKind: JsonValueKind.Object } json || !json.TryGetProperty("id", out var id) || !id.TryGetInt64(out var passkeyId))
            return SitesJson.Error(StatusCodes.Status400BadRequest, "bad_request", "Send {\"id\"}.");
        if (passkeyId == ticket.Passkey)
            return SitesJson.Error(StatusCodes.Status409Conflict, "this_device", "This is the passkey of this device. Remove it from another device or the dashboard.");
        if (await store.DeleteAsync(login.OwnerUserId, passkeyId, http.RequestAborted) == 0)
            return SitesJson.Error(StatusCodes.Status404NotFound, "passkey_not_found", "You have no passkey with this id.");
        await audit.RecordAsync(login.OwnerUserId, "site.passkey.revoke", $"passkey {passkeyId}",
            string.Create(CultureInfo.InvariantCulture, $"site {site}; address {Address(http)}; from passkey {ticket.Passkey}"), http.RequestAborted);
        return SitesJson.Ok(new RemovedJson(1));
    }

    /// <summary>
    /// SITE-39: the way back from Dalan's login of "Add this device". Only the site's owner gets a one-time link (SITE-31) and
    /// goes to the page that adds the passkey; no login cookie is set.
    /// </summary>
    public async Task AddCallbackAsync(HttpContext http, string site, SiteLogin login)
    {
        var (ticket, user, error) = await loginGate.RedeemAsync(http, site, LoginGate.AddPasskey);
        if (error is null && user!.Subject != proxyLogin.SubjectOf(site, login.OwnerUserId)) error = "login_failed";
        // SITE-60: a passkey made meanwhile closes this door too.
        if (error is null && await locks.NeedsProofAsync(login.OwnerUserId, http.RequestAborted)) error = "passkey_proof_required";
        if (error is not null)
        {
            await RegisterFailedAsync(http, site, $"add: {error}", login.OwnerUserId);
            await PageAsync(http, error is "login_denied" or "passkey_proof_required" ? StatusCodes.Status403Forbidden : StatusCodes.Status400BadRequest, error);
            return;
        }

        // SITE-75: the language chosen on Dalan; one already kept on this host is the person's own choice here.
        if (PageLanguage.Kept(http) is null) PageLanguage.Keep(http, options.CurrentValue.PasskeyDeviceDays);
        var token = await store.NewLinkAsync(login.OwnerUserId, site, http.RequestAborted);
        await audit.RecordAsync(login.OwnerUserId, "site.passkey.link", $"site {site}", $"address {Address(http)}; this device", http.RequestAborted);
        http.Response.Headers.CacheControl = "no-store";
        // The token is after "#", so no log keeps it.
        http.Response.Redirect($"{PagePath}/register?r={Uri.EscapeDataString(ticket!.Return)}#{token}");
    }

    /// <summary>SITE-40: a notice in the owner's inbox (pushed, else SMS). A notice that fails does not undo the passkey.</summary>
    private async Task TellOwnerAsync(long ownerUserId, string site, string label, string address, CancellationToken cancellationToken)
    {
        var host = $"{site}.{options.CurrentValue.Domain}";
        try
        {
            await inbox.AddAsync(ownerUserId, $"کلید عبور جدید روی {host}",
                $"دستگاه: {label} · نشانی: {address}. اگر این کلید را شما نساخته‌اید، آن را در «برنامه‌های من» حذف کنید. New passkey \"{label}\" on {host} from {address}. If you didn't add it, remove it in My apps.",
                "/dashboard/apps", cancellationToken);
        }
#pragma warning disable CA1031 // The passkey is saved; a notice that failed must not fail the owner's call.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        {
            Log.NoticeFailed(logger, site, exception.GetType().Name);
        }
    }

    private async Task RegisterFailedAsync(HttpContext http, string site, string reason, long? ownerUserId = null)
    {
        var address = Address(http);
        Log.RegisterFailed(logger, site, address, reason);
        var owner = ownerUserId ?? (await logins.FindAsync(site, http.RequestAborted))?.OwnerUserId;
        if (owner is { } id)
            await audit.RecordAsync(id, "site.passkey.register_failed", $"site {site}", $"address {address}; {reason}", http.RequestAborted);
    }

    private static IResult LinkFailed() =>
        SitesJson.Error(StatusCodes.Status400BadRequest, "link_used_or_expired", "This link was used or is too old. Run: dalan passkey link");

    /// <summary>SITE-31: the link of the body's token, only on a site of the link's owner.</summary>
    private async Task<PasskeyLinkRow?> LinkAsync(HttpContext http, string site, JsonElement? body)
    {
        if (Text(body, "token") is not { Length: > 0 and <= 100 } token) return null;
        var link = await store.FindLinkAsync(token, http.RequestAborted);
        if (link is null) return null;
        var owner = (await logins.FindAsync(site, http.RequestAborted))?.OwnerUserId;
        return owner == link.OwnerUserId ? link : null;
    }

    /// <summary>SITE-32: the session of this site's owner on this site, with a passkey that still exists; else null.</summary>
    private PasskeyTicket? Read(HttpContext http, string site, long ownerUserId)
    {
        var ticket = Unprotect<PasskeyTicket>(_session, http.Request.Cookies[Cookie]);
        return ticket is not null && ticket.Site == site && ticket.Owner == ownerUserId
            && ticket.Expires > time.GetUtcNow().ToUnixTimeMilliseconds() && store.IsLive(ticket.Passkey, ownerUserId)
            ? ticket
            : null;
    }

    private async Task SetSessionAsync(HttpContext http, string site, long passkeyId, long ownerUserId)
    {
        var name = (await users.FindAsync(ownerUserId, http.RequestAborted))?.DisplayName ?? "";
        var now = time.GetUtcNow();
        var lifetime = TimeSpan.FromHours(options.CurrentValue.PasskeyLoginHours);
        var ticket = new PasskeyTicket(site, passkeyId, ownerUserId, now.ToUnixTimeMilliseconds(), now.Add(lifetime).ToUnixTimeMilliseconds(), name);
        http.Response.Cookies.Append(Cookie, Protect(_session, ticket), CookieOptions(lifetime));
        // SITE-54: next time the page asks for the passkey at once.
        http.Response.Cookies.Append(DeviceCookie, "1", CookieOptions(TimeSpan.FromDays(options.CurrentValue.PasskeyDeviceDays)));
    }

    public static void Logout(HttpContext http) => http.Response.Cookies.Delete(Cookie, CookieOptions(lifetime: null));

    private void StartCeremony(HttpContext http, string site, string kind, byte[] challenge)
    {
        var lifetime = TimeSpan.FromMinutes(options.CurrentValue.PasskeyStateMinutes);
        var ticket = new CeremonyTicket(site, kind, Base64Url.EncodeToString(challenge), time.GetUtcNow().Add(lifetime).ToUnixTimeMilliseconds());
        http.Response.Cookies.Append(StateCookie, Protect(_state, ticket), CookieOptions(lifetime));
    }

    /// <summary>The challenge of this ceremony, once: the state cookie goes with this answer.</summary>
    private byte[]? EndCeremony(HttpContext http, string site, string kind)
    {
        var ticket = Unprotect<CeremonyTicket>(_state, http.Request.Cookies[StateCookie]);
        http.Response.Cookies.Delete(StateCookie, CookieOptions(lifetime: null));
        return ticket is not null && ticket.Site == site && ticket.Kind == kind && ticket.Expires > time.GetUtcNow().ToUnixTimeMilliseconds()
            ? Base64Url.DecodeFromChars(ticket.Challenge)
            : null;
    }

    private Fido2 Fido(string site) => new(Configuration(site), metadataService: null);

    private Fido2Configuration Configuration(string site)
    {
        var settings = options.CurrentValue;
        return new Fido2Configuration
        {
            RPID = settings.PasskeyRpId,
            RPName = "Dalan",
            Origins = new HashSet<string>(StringComparer.Ordinal) { settings.UrlOf(site) },
            Timeout = (uint)(settings.PasskeyStateMinutes * 60_000),
        };
    }

    private AssertionOptions LoginOptions(string site, List<PasskeyRow> keys, byte[] challenge) =>
        AssertionOptions.Create(Configuration(site), challenge, [.. keys.Select(k => new PublicKeyCredentialDescriptor(k.CredentialId))],
            UserVerificationRequirement.Required, new AuthenticationExtensionsClientInputs());

    private CredentialCreateOptions RegisterOptions(string site, byte[] handle, string name, List<PasskeyRow> keys, byte[] challenge) =>
        CredentialCreateOptions.Create(Configuration(site), challenge,
            new Fido2User { Id = handle, Name = name, DisplayName = name },
            new AuthenticatorSelection { ResidentKey = ResidentKeyRequirement.Required, UserVerification = UserVerificationRequirement.Required },
            AttestationConveyancePreference.None,
            [.. keys.Select(k => new PublicKeyCredentialDescriptor(k.CredentialId))],
            new AuthenticationExtensionsClientInputs { CredProps = true },
            Algorithms);

    /// <summary>
    /// SITE-35: a call that may change something (not GET, HEAD or OPTIONS), or an upgrade, whose Origin is not the site's own.
    /// No Origin is a client that is not a browser page, which the cookie alone does not help.
    /// </summary>
    private bool ForeignOrigin(HttpContext http, string site, bool upgrade)
    {
        var method = http.Request.Method;
        if (!upgrade && (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))) return false;
        var origin = http.Request.Headers.Origin.ToString();
        return origin.Length > 0 && !string.Equals(origin, options.CurrentValue.UrlOf(site), StringComparison.OrdinalIgnoreCase);
    }

    private async Task OwnPageAsync(HttpContext http, string site, string kind, bool passkeySite = true, bool canAdd = true)
    {
        var nonce = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));
        var response = http.Response;
        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = "text/html; charset=utf-8";
        response.Headers.CacheControl = "no-store";
        response.Headers.ContentSecurityPolicy =
            $"default-src 'none'; script-src 'nonce-{nonce}'; style-src 'nonce-{nonce}'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        response.Headers.XFrameOptions = "DENY";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers.XContentTypeOptions = "nosniff";
        if (HttpMethods.IsHead(http.Request.Method)) return;
        var english = PageLanguage.English(http);
        await response.WriteAsync(kind == PasskeyPage.Device
            ? PasskeyPage.RenderDevice(site, nonce, options.CurrentValue.PasskeyQrMinutes, LoginGate.LocalPath(http.Request.Query["r"].ToString()), english)
            : kind == PasskeyPage.Bot
            ? PasskeyPage.RenderBot(site, nonce, english)
            : PasskeyPage.Render(kind, site, nonce, http.Request.Query["fresh"] == "1", english, http.Request.Cookies[DeviceCookie] == "1", passkeySite, canAdd),
            http.RequestAborted);
    }

    private static Task PageAsync(HttpContext http, int status, string code)
    {
        http.Response.StatusCode = status;
        http.Response.Headers["Dalan-Error"] = code;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.ContentType = "text/html; charset=utf-8";
        return http.Response.WriteAsync(Proxy.SitePages.Render(code, http.Request.Headers.AcceptLanguage.ToString()), http.RequestAborted);
    }

    private static Task Json(HttpContext http, IResult result) => result.ExecuteAsync(http);

    private static IResult Raw(string json) => Results.Text(json, "application/json; charset=utf-8");

    /// <summary>Only a path of this host: "//host" or "/\host" would leave it.</summary>
    private static string Back(JsonElement? body)
    {
        var back = Text(body, "return") ?? "/";
        return back.Length == 0 || back[0] != '/' || back.StartsWith("//", StringComparison.Ordinal) || back.StartsWith("/\\", StringComparison.Ordinal)
            ? "/"
            : back;
    }

    internal static string Address(HttpContext http) => http.Connection.RemoteIpAddress is { } address
        ? (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString()
        : "";

    private static async Task<JsonElement?> ReadAsync(HttpContext http)
    {
        const int max = 64 * 1024;
        if (http.Request.ContentLength > max) return null;
        if (http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
            size.MaxRequestBodySize = max;
        try
        {
            using var document = await JsonDocument.ParseAsync(http.Request.Body, cancellationToken: http.RequestAborted);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (Exception exception) when (exception is JsonException or BadHttpRequestException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement? body, string name) =>
        body is { } json && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static T? Parse<T>(JsonElement? body) where T : class
    {
        if (body is not { } json || !json.TryGetProperty("credential", out var credential) || credential.ValueKind != JsonValueKind.Object)
            return null;
        try
        {
            return credential.Deserialize<T>();
        }
        catch (Exception exception) when (exception is JsonException or FormatException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    private static CookieOptions CookieOptions(TimeSpan? lifetime) => new()
    {
        HttpOnly = true,
        Secure = true,
        // Lax: a link to the site from another app still finds the session.
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = lifetime,
    };

    private static string Protect<T>(IDataProtector protector, T value) =>
        protector.Protect(JsonSerializer.Serialize(value, SitesJson.Options));

    private static T? Unprotect<T>(IDataProtector protector, string? text) where T : class
    {
        if (string.IsNullOrEmpty(text)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(protector.Unprotect(text), SitesJson.Options);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or JsonException)
        {
            return null;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(EventId = 7301, Level = LogLevel.Information, Message = "Passkey login on {Site} from {Address} with passkey {Passkey}")]
        public static partial void LoggedIn(ILogger logger, string site, string address, long passkey);

        [LoggerMessage(EventId = 7302, Level = LogLevel.Warning, Message = "Passkey login failed on {Site} from {Address}: {Reason}")]
        public static partial void LoginFailed(ILogger logger, string site, string address, string reason);

        [LoggerMessage(EventId = 7303, Level = LogLevel.Information, Message = "Passkey {Passkey} added on {Site} from {Address}")]
        public static partial void Registered(ILogger logger, string site, string address, long passkey);

        [LoggerMessage(EventId = 7304, Level = LogLevel.Warning, Message = "Passkey add failed on {Site} from {Address}: {Reason}")]
        public static partial void RegisterFailed(ILogger logger, string site, string address, string reason);

        [LoggerMessage(EventId = 7305, Level = LogLevel.Warning, Message = "Passkey calls limited on {Site} from {Address}")]
        public static partial void Limited(ILogger logger, string site, string address);

        [LoggerMessage(EventId = 7306, Level = LogLevel.Error, Message = "The owner of {Site} could not be told of a new passkey ({Error})")]
        public static partial void NoticeFailed(ILogger logger, string site, string error);
    }
}
