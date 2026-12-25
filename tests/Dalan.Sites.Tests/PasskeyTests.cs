using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Agent;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>SITE-29 to SITE-37, SITE-39 to SITE-42, SITE-54 to SITE-56, AGT-19: a site only its owner opens, with a passkey.</summary>
public partial class PasskeyTests(PostgresServer postgres)
{
    private const string Vault = $"https://vault.{Domain}";

    private static readonly string[] BadFresh = ["admin"];

    private sealed record Owner(HttpClient Builder, long UserId, string Key, HttpClient Agent, string Session);

    /// <summary>A builder with the online site "vault" (and more names), "vault" in mode passkey.</summary>
    private static async Task<Owner> OwnerAsync(DalanApp app, string[]? fresh = null, string name = "Builder", params string[] more)
    {
        var (builder, userId, key) = await app.BuilderAsync(name);
        var agent = app.Agent(key);
        var session = await agent.SessionAsync(["vault", .. more]);
        await SetModeAsync(builder, "vault", "passkey", fresh);
        return new Owner(builder, userId, key, agent, session);
    }

    private static async Task<long> SiteIdAsync(HttpClient builder, string site) =>
        (await builder.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites").EnumerateArray()
            .Single(s => s.GetProperty("name").GetString() == site).GetProperty("id").GetInt64();

    private static async Task<JsonElement> SetModeAsync(HttpClient builder, string site, string mode, string[]? fresh = null)
    {
        var response = await builder.PutAsJsonAsync($"/api/sites/{await SiteIdAsync(builder, site)}/login", new { mode, fresh }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    /// <summary>SITE-62: the proof of the test computer; <see cref="ProvenAsync"/> locks a site with it.</summary>
    private const string Proof = "test-computer-proof-0123456789";

    /// <summary>SITE-62: locks the site to the test computer as setup would after a passkey's approval (straight in the table).</summary>
    private static async Task ProvenAsync(DalanApp app, HttpClient builder, string site = "vault")
    {
        var siteId = await SiteIdAsync(builder, site);
        await PostgresServer.ExecuteAsync(app.ConnectionString, string.Create(CultureInfo.InvariantCulture, $"""
            INSERT INTO sites.console_locks (site_id, proof_hash, tunnel_hash, created_at)
            VALUES ({siteId}, sha256(convert_to('{Proof}', 'UTF8')), sha256(convert_to('test-tunnel-token-0123456789', 'UTF8')), now())
            ON CONFLICT (site_id) DO NOTHING
            """));
    }

    /// <summary>
    /// SITE-31: a link from the API; returns the token after "#". Once the owner has a passkey (SITE-60) the call needs the
    /// computer's proof: with <paramref name="app"/> the site is locked to the test computer and the proof goes along.
    /// </summary>
    private static async Task<string> LinkAsync(HttpClient builder, string? site = "vault", DalanApp? app = null)
    {
        if (app is not null) await ProvenAsync(app, builder, site ?? "vault");
        var response = await builder.PostAsJsonAsync("/api/sites/passkeys/links", app is null ? new { site, proof = (string?)null } : new { site, proof = (string?)Proof }, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var url = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("url").GetString()!;
        Assert.StartsWith($"https://{site ?? "vault"}.{Domain}/.dalan/passkey/register#", url);
        return url[(url.IndexOf('#') + 1)..];
    }

    /// <summary>The page's own POST: JSON, with the site's Origin, as the browser sends it.</summary>
    private static Task<HttpResponseMessage> PostAsync(HttpClient visitor, string path, object body, string origin = Vault)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("Origin", origin);
        return visitor.SendAsync(request, Cancel);
    }

    /// <summary>The origin of the page that calls: the visitor's own host (the passkey page lives there).</summary>
    private static string Page(HttpClient visitor) => visitor.BaseAddress!.GetLeftPart(UriPartial.Authority);

    private static async Task<JsonElement> JsonOf(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);

    /// <summary>SITE-31: the register page's two calls. Returns the answer of the second.</summary>
    private static async Task<HttpResponseMessage> RegisterAsync(
        HttpClient visitor, SoftAuthenticator passkey, string token, string origin = Vault, bool verified = true)
    {
        var page = Page(visitor);
        var options = await PostAsync(visitor, "/.dalan/passkey/register/options", new { token }, page);
        if (options.StatusCode != HttpStatusCode.OK) return options;
        var credential = passkey.Create(await JsonOf(options), origin, verified);
        return await PostAsync(visitor, "/.dalan/passkey/register", new { token, name = "iPhone", credential, @return = "/" }, page);
    }

    /// <summary>SITE-30: the login page's two calls. Returns the answer of the second.</summary>
    private static async Task<HttpResponseMessage> LoginAsync(HttpClient visitor, SoftAuthenticator passkey, string origin = Vault, bool verified = true)
    {
        var page = Page(visitor);
        var options = await PostAsync(visitor, "/.dalan/passkey/login/options", new { }, page);
        Assert.Equal(HttpStatusCode.OK, options.StatusCode);
        var credential = passkey.Get(await JsonOf(options), origin, verified);
        return await PostAsync(visitor, "/.dalan/passkey/login", new { credential, @return = "/notes" }, page);
    }

    /// <summary>The owner's browser on "vault" with a passkey added by a link (which also logs in).</summary>
    private static async Task<(HttpClient Visitor, SoftAuthenticator Passkey)> RegisteredAsync(DalanApp app, Owner owner, string endPoint = "5.6.7.8:1234")
    {
        var visitor = app.Visitor("vault", endPoint);
        var passkey = new SoftAuthenticator();
        var first = (await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites/passkeys", Cancel)).GetProperty("passkeys").GetArrayLength() == 0;
        var done = await RegisterAsync(visitor, passkey, await LinkAsync(owner.Builder, app: first ? null : app));
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        return (visitor, passkey);
    }

    /// <summary>The visitor's request reaches the site: the agent answers it.</summary>
    private static async Task<HttpResponseMessage> ThroughAsync(Owner owner, Task<HttpResponseMessage> page, string text = "ok")
    {
        var request = Assert.Single(await owner.Agent.PollAsync(owner.Session));
        await owner.Agent.AnswerAsync(owner.Session, request.GetProperty("id").GetInt64(), 200, text);
        return await page;
    }

    private static async Task AgentGotNothingAsync(Owner owner) => Assert.Empty(await owner.Agent.PollAsync(owner.Session, timeout: 0));

    private static Task<long> AuditCountAsync(DalanApp app, string action) =>
        PostgresServer.ScalarAsync<long>(app.ConnectionString, $"SELECT count(*) FROM admin.audit_log WHERE action = '{action}'");

    [Fact]
    [Trait("Rule", "SITE-29")]
    [Trait("Rule", "SITE-55")]
    public async Task SITE29_stranger_is_sent_to_the_passkey_page_and_the_site_gets_nothing()
    {
        await using var app = await StartAsync(postgres, ("Admin:SiteUrl", Issuer));
        var owner = await OwnerAsync(app);
        var stranger = app.Visitor("vault");

        var response = await stranger.GetAsync("/notes?id=1", Cancel);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/.dalan/passkey?r=%2Fnotes%3Fid%3D1", response.Headers.Location!.OriginalString);
        await AgentGotNothingAsync(owner);
        // SITE-55: the login page, which first tries a passkey the browser may have; no mark and no "Add this device".
        // A stranger's browser finds none and goes on to Dalan's login (tests/client-e2e/passkey.spec.ts).
        var page = await stranger.GetAsync(response.Headers.Location.OriginalString, Cancel);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync(Cancel);
        Assert.Contains("""<main data-kind="login" data-mark="0" data-login="1" data-add="1">""", html);
        Assert.DoesNotContain("Add this device", html);
        // The way on is Dalan's login, which lets only the owner through (SITE-41).
        var add = await stranger.GetAsync("/.dalan/passkey/add?r=%2Fnotes", Cancel);
        Assert.StartsWith(Issuer + "/oauth/authorize?", add.Headers.Location!.ToString());
        Assert.Contains("redirect_uri=" + Uri.EscapeDataString($"{Vault}/.dalan/callback"), add.Headers.Location.Query);
        await AgentGotNothingAsync(owner);
    }

    [Fact]
    [Trait("Rule", "SITE-55")]
    public async Task SITE55_a_browser_that_has_a_passkey_is_asked_at_once_with_no_add_this_device()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (visitor, passkey) = await RegisteredAsync(app, owner);
        // The session's hours pass; the device mark stays.
        app.Time.Advance(TimeSpan.FromHours(25));

        var page = await OpenAsync(visitor, "/.dalan/passkey?r=%2Fnotes", "en");

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        // The page is Dalan's, with a strict policy: only its own script, never in a frame.
        var policy = page.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.Contains("script-src 'nonce-", policy);
        var html = await page.Content.ReadAsStringAsync(Cancel);
        // It asks the browser as soon as it loads; Dalan's login shows only after a failed try.
        Assert.Contains("""<main data-kind="login" data-mark="1" data-login="1" data-add="0">""", html);
        Assert.Contains("navigator.credentials.get", html);
        // SITE-60: the owner has a passkey, so a failed try shows the new-device line, never Dalan's login.
        Assert.DoesNotContain("id=\"add\"", html);
        Assert.Matches("""<p\b[^>]*\bid="newdevice"[^>]*\bhidden\b""", html);
        Assert.Contains("Settings > Add a device", html);
        Assert.DoesNotContain("Add this device", html);
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-54")]
    public async Task SITE54_a_passkey_login_sets_the_device_mark_and_the_mark_alone_opens_nothing()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (_, passkey) = await RegisteredAsync(app, owner);

        var login = await LoginAsync(app.Visitor("vault"), passkey);

        var mark = Assert.Single(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-dalan_passkey_device=", StringComparison.Ordinal));
        Assert.Contains("httponly", mark, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", mark, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", mark, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", mark, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"max-age={400 * 86400}", mark, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", mark, StringComparison.OrdinalIgnoreCase);

        // The mark alone, with no session: the site gets nothing, the browser gets the login page.
        var bare = app.CreateClient(new() { BaseAddress = new Uri(Vault), AllowAutoRedirect = false, HandleCookies = false });
        using var notes = new HttpRequestMessage(HttpMethod.Get, "/notes");
        notes.Headers.Add("Cookie", mark.Split(';')[0]);
        var response = await bare.SendAsync(notes, Cancel);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/.dalan/passkey?r=%2Fnotes", response.Headers.Location!.OriginalString);
        await AgentGotNothingAsync(owner);
        using var gate = new HttpRequestMessage(HttpMethod.Get, "/.dalan/passkey?r=%2Fnotes");
        gate.Headers.Add("Cookie", mark.Split(';')[0]);
        Assert.Equal(HttpStatusCode.OK, (await bare.SendAsync(gate, Cancel)).StatusCode);
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-29")]
    public async Task SITE29_a_call_or_an_upgrade_with_no_session_gets_401()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var visitor = app.Visitor("vault");

        var post = await visitor.PostAsync("/api", new StringContent("x"), Cancel);
        using var upgrade = new HttpRequestMessage(HttpMethod.Get, "/live");
        upgrade.Headers.Add("Connection", "Upgrade");
        upgrade.Headers.Add("Upgrade", "websocket");
        upgrade.Headers.Add("Sec-WebSocket-Version", "13");
        upgrade.Headers.Add("Sec-WebSocket-Key", "dGhlIHNhbXBsZSBub25jZQ==");
        var socket = await visitor.SendAsync(upgrade, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, post.StatusCode);
        Assert.Equal("passkey_required", post.SiteError());
        Assert.Equal(HttpStatusCode.Unauthorized, socket.StatusCode);
        Assert.Equal("passkey_required", socket.SiteError());
        await AgentGotNothingAsync(owner);
    }

    [Fact]
    [Trait("Rule", "SITE-29")]
    public async Task SITE29_the_mode_is_set_and_read_back_and_dalan_login_stays_on_with_on_true()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app, fresh: ["/admin"]);

        var site = (await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites")[0];
        Assert.Equal("passkey", site.GetProperty("login_mode").GetString());
        Assert.False(site.GetProperty("login").GetBoolean());
        Assert.Equal("/admin", site.GetProperty("fresh")[0].GetString());

        var response = await owner.Builder.PutAsJsonAsync($"/api/sites/{site.GetProperty("id").GetInt64()}/login", new { on = true }, Cancel);
        var dalan = await JsonOf(response);
        Assert.Equal("dalan", dalan.GetProperty("login_mode").GetString());
        Assert.True(dalan.GetProperty("login").GetBoolean());
        Assert.Equal(1, await AuditCountAsync(app, "site.login.passkey"));
        var bad = await owner.Builder.PutAsJsonAsync($"/api/sites/{site.GetProperty("id").GetInt64()}/login", new { mode = "passkey", fresh = BadFresh }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    [Trait("Rule", "SITE-30")]
    public async Task SITE30_owner_logs_in_with_the_passkey_and_reaches_the_site()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (_, passkey) = await RegisteredAsync(app, owner);
        var visitor = app.Visitor("vault", "5.6.7.9:2222");

        var options = await PostAsync(visitor, "/.dalan/passkey/login/options", new { });
        var json = await JsonOf(options);
        Assert.Equal(Domain, json.GetProperty("rpId").GetString());
        Assert.Equal("required", json.GetProperty("userVerification").GetString());
        var login = await PostAsync(visitor, "/.dalan/passkey/login", new { credential = passkey.Get(json, Vault), @return = "/notes" });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal("/notes", (await JsonOf(login)).GetProperty("next").GetString());
        var page = await ThroughAsync(owner, visitor.GetAsync("/notes", Cancel), "secret notes");
        Assert.Equal("secret notes", await page.Content.ReadAsStringAsync(Cancel));
        // ADM-01: the login is in the access log as the owner, with the real address and port.
        Assert.Contains($"User {owner.UserId} 5.6.7.9 2222", await app.AccessLogAsync());
        Assert.Equal(1, await AuditCountAsync(app, "site.passkey.login"));
        Assert.Equal(1, await AuditCountAsync(app, "site.passkey.register"));
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-30")]
    public async Task SITE30_registration_asks_for_a_verified_discoverable_passkey_of_the_sites_domain()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var token = await LinkAsync(owner.Builder);

        var options = await JsonOf(await PostAsync(app.Visitor("vault"), "/.dalan/passkey/register/options", new { token }));

        Assert.Equal(Domain, options.GetProperty("rp").GetProperty("id").GetString());
        var selection = options.GetProperty("authenticatorSelection");
        Assert.Equal("required", selection.GetProperty("residentKey").GetString());
        Assert.Equal("required", selection.GetProperty("userVerification").GetString());
        Assert.Equal("none", options.GetProperty("attestation").GetString());
        // SITE-30: the user handle is random (32 bytes), not the user id.
        Assert.Equal(32, System.Buffers.Text.Base64Url.DecodeFromChars(options.GetProperty("user").GetProperty("id").GetString()).Length);
    }

    [Fact]
    [Trait("Rule", "SITE-30")]
    public async Task SITE30_wrong_origin_or_no_user_verification_fails()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (_, passkey) = await RegisteredAsync(app, owner);

        foreach (var (origin, verified) in new[] { ($"https://evil.{Domain}", true), (Vault, false) })
        {
            var login = await LoginAsync(app.Visitor("vault"), passkey, origin, verified);
            Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
            Assert.Equal("passkey_failed", await login.ErrorCodeAsync());
            Assert.DoesNotContain(login.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
                c => c.StartsWith("__Host-dalan_passkey=", StringComparison.Ordinal));
        }

        // Registration checks the same: no user verification, no passkey.
        using var unverified = new SoftAuthenticator();
        Assert.Equal("passkey_failed", await (await RegisterAsync(app.Visitor("vault"), unverified, await LinkAsync(owner.Builder, app: app), verified: false)).ErrorCodeAsync());
        Assert.Equal(2, await AuditCountAsync(app, "site.passkey.login_failed"));
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-30")]
    public async Task SITE30_a_passkey_of_another_owner_does_not_open_the_site()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        using var mine = (await RegisteredAsync(app, owner)).Passkey;
        var (stranger, _, strangerKey) = await app.BuilderAsync("Stranger");
        await app.Agent(strangerKey).SessionAsync("diary");
        await SetModeAsync(stranger, "diary", "passkey");
        using var theirs = new SoftAuthenticator();
        var diary = app.Visitor("diary");
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(diary, theirs, await LinkAsync(stranger, "diary"), $"https://diary.{Domain}")).StatusCode);

        var login = await LoginAsync(app.Visitor("vault"), theirs);

        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
        Assert.Equal("passkey_failed", await login.ErrorCodeAsync());
        Assert.Equal(1, await AuditCountAsync(app, "site.passkey.login_failed"));
    }

    [Fact]
    [Trait("Rule", "SITE-31")]
    public async Task SITE31_the_link_works_once()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var token = await LinkAsync(owner.Builder);
        using var first = new SoftAuthenticator();
        using var second = new SoftAuthenticator();

        var made = await RegisterAsync(app.Visitor("vault"), first, token);
        var again = await RegisterAsync(app.Visitor("vault"), second, token);

        Assert.Equal(HttpStatusCode.OK, made.StatusCode);
        Assert.Contains(made.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-dalan_passkey=", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("link_used_or_expired", await again.ErrorCodeAsync());
        var list = await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites/passkeys", Cancel);
        Assert.Equal("iPhone", Assert.Single(list.GetProperty("passkeys").EnumerateArray()).GetProperty("name").GetString());
        // The token is kept only as its SHA-256 hash.
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM sites.passkey_links WHERE token_hash = sha256(convert_to('{token}', 'UTF8'))"));
    }

    [Fact]
    [Trait("Rule", "SITE-31")]
    public async Task SITE31_an_old_link_or_a_site_of_another_owner_fails()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (stranger, _, strangerKey) = await app.BuilderAsync("Stranger");
        await app.Agent(strangerKey).SessionAsync("diary");
        using var passkey = new SoftAuthenticator();

        var elsewhere = await RegisterAsync(app.Visitor("diary"), passkey, await LinkAsync(owner.Builder), $"https://diary.{Domain}");
        // Another builder cannot make a link on vault; a builder with no site gets no_site.
        var refused = await stranger.PostAsJsonAsync("/api/sites/passkeys/links", new { site = "vault" }, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        var (empty, _, _) = await app.BuilderAsync("Empty");
        var none = await empty.PostAsJsonAsync("/api/sites/passkeys/links", new { }, Cancel);
        Assert.Equal("no_site", await none.ErrorCodeAsync());
        var token = await LinkAsync(owner.Builder);
        app.Time.Advance(TimeSpan.FromMinutes(16));
        var late = await RegisterAsync(app.Visitor("vault"), passkey, token);

        Assert.Equal("link_used_or_expired", await elsewhere.ErrorCodeAsync());
        Assert.Equal("link_used_or_expired", await late.ErrorCodeAsync());
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM sites.passkeys"));
        Assert.Equal(2, await AuditCountAsync(app, "site.passkey.register_failed"));
    }

    [Fact]
    [Trait("Rule", "SITE-32")]
    public async Task SITE32_the_cookie_is_host_only_httponly_secure_and_lax()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (_, passkey) = await RegisteredAsync(app, owner);

        var login = await LoginAsync(app.Visitor("vault"), passkey);

        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-dalan_passkey=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"max-age={24 * 3600}", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-32")]
    public async Task SITE32_the_cookie_of_one_site_does_not_open_another_site_of_the_owner()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app, more: ["diary"]);
        await SetModeAsync(owner.Builder, "diary", "passkey");
        var (_, passkey) = await RegisteredAsync(app, owner);
        var login = await LoginAsync(app.Visitor("vault"), passkey);
        var cookie = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-dalan_passkey=", StringComparison.Ordinal)).Split(';')[0];

        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("Cookie", cookie);
        var diary = app.CreateClient(new() { BaseAddress = new Uri($"https://diary.{Domain}"), AllowAutoRedirect = false, HandleCookies = false });
        var response = await diary.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/.dalan/passkey", response.Headers.Location!.OriginalString);
        // After a login there, one passkey opens both (one relying party).
        var both = await LoginAsync(app.Visitor("diary"), passkey, $"https://diary.{Domain}");
        Assert.Equal(HttpStatusCode.OK, both.StatusCode);
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-32")]
    public async Task SITE32_the_session_ends_after_its_hours_and_the_proxy_cookies_never_reach_the_site()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (visitor, passkey) = await RegisteredAsync(app, owner);

        using var withOwn = new HttpRequestMessage(HttpMethod.Get, "/");
        withOwn.Headers.Add("Cookie", "theme=dark");
        var page = visitor.SendAsync(withOwn, Cancel);
        var request = Assert.Single(await owner.Agent.PollAsync(owner.Session));
        await owner.Agent.AnswerAsync(owner.Session, request.GetProperty("id").GetInt64(), 200, "ok");
        Assert.Equal(HttpStatusCode.OK, (await page).StatusCode);
        var cookies = string.Join(";", request.GetProperty("headers").GetProperty("Cookie").EnumerateArray().Select(c => c.GetString()));
        Assert.Contains("theme=dark", cookies);
        Assert.DoesNotContain("__Host-dalan", cookies);
        // 24 hours from the passkey check, however often it is used: a use never makes it longer.
        app.Time.Advance(TimeSpan.FromHours(23));
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/.dalan/passkey/devices", Cancel)).StatusCode);
        app.Time.Advance(TimeSpan.FromMinutes(61));
        var late = await visitor.GetAsync("/", Cancel);

        Assert.Equal(HttpStatusCode.Redirect, late.StatusCode);
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-33")]
    public async Task SITE33_revoke_all_ends_every_session_and_every_link()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (visitor, first) = await RegisteredAsync(app, owner);
        using var second = (await RegisteredAsync(app, owner, "5.6.7.11:1")).Passkey;
        var unused = await LinkAsync(owner.Builder, app: app);
        Assert.Equal(2, (await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites/passkeys", Cancel)).GetProperty("passkeys").GetArrayLength());

        var revoke = await owner.Builder.DeleteAsync("/api/sites/passkeys", Cancel);

        Assert.Equal(2, (await JsonOf(revoke)).GetProperty("removed").GetInt32());
        Assert.Equal(0, (await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites/passkeys", Cancel)).GetProperty("passkeys").GetArrayLength());
        var old = await visitor.GetAsync("/", Cancel);
        Assert.Equal(HttpStatusCode.Redirect, old.StatusCode);
        Assert.StartsWith("/.dalan/passkey", old.Headers.Location!.OriginalString);
        using var third = new SoftAuthenticator();
        Assert.Equal("link_used_or_expired", await (await RegisterAsync(app.Visitor("vault"), third, unused)).ErrorCodeAsync());
        Assert.Equal(1, await AuditCountAsync(app, "site.passkey.revoke_all"));
        first.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-33")]
    public async Task SITE33_remove_one_passkey()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (visitor, passkey) = await RegisteredAsync(app, owner);
        var id = (await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites/passkeys", Cancel)).GetProperty("passkeys")[0].GetProperty("id").GetInt64();
        var (stranger, _, _) = await app.BuilderAsync("Stranger");

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/sites/passkeys/{id}", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Builder.DeleteAsync($"/api/sites/passkeys/{id}", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await visitor.GetAsync("/", Cancel)).StatusCode);
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-34")]
    public async Task SITE34_too_many_tries_from_one_address_get_429_and_failed_tries_are_audited()
    {
        await using var app = await StartAsync(postgres, ("Sites:PasskeyCallsPerMinute", "3"));
        var owner = await OwnerAsync(app);
        var visitor = app.Visitor("vault", "9.9.9.9:1");
        using var unknown = new SoftAuthenticator();
        var fake = unknown.Get(JsonElement.Parse("""{"rpId":"sites.test","challenge":"AAAA"}"""), Vault);

        var answers = new List<HttpResponseMessage>();
        for (var i = 0; i < 4; i++) answers.Add(await PostAsync(visitor, "/.dalan/passkey/login", new { credential = fake }));

        Assert.All(answers.Take(3), a => Assert.Equal(HttpStatusCode.BadRequest, a.StatusCode));
        Assert.Equal(HttpStatusCode.TooManyRequests, answers[3].StatusCode);
        Assert.Equal("too_many_attempts", await answers[3].ErrorCodeAsync());
        Assert.Equal(3, await AuditCountAsync(app, "site.passkey.login_failed"));
        Assert.Equal(3, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM admin.audit_log WHERE action = 'site.passkey.login_failed' AND user_id = {owner.UserId} AND target = 'site vault' AND detail LIKE 'address 9.9.9.9;%'"));
        // Another address may still try, and the next minute opens again.
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(app.Visitor("vault", "9.9.9.8:1"), "/.dalan/passkey/login", new { credential = fake })).StatusCode);
        app.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(visitor, "/.dalan/passkey/login", new { credential = fake })).StatusCode);
    }

    [Fact]
    [Trait("Rule", "SITE-35")]
    public async Task SITE35_a_call_from_another_site_is_refused_also_with_the_owners_cookie()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (visitor, passkey) = await RegisteredAsync(app, owner);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/delete-all") { Content = new StringContent("x") };
        request.Headers.Add("Origin", $"https://evil.{Domain}");
        var response = await visitor.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("cross_origin", response.SiteError());
        await AgentGotNothingAsync(owner);
        // The site's own page may post.
        using var own = new HttpRequestMessage(HttpMethod.Post, "/api/save") { Content = new StringContent("x") };
        own.Headers.Add("Origin", Vault);
        Assert.Equal(HttpStatusCode.OK, (await ThroughAsync(owner, visitor.SendAsync(own, Cancel))).StatusCode);
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-36")]
    public async Task SITE36_a_sensitive_path_asks_for_a_fresh_passkey()
    {
        // The agent stays online over the 6 minutes of the test clock.
        await using var app = await StartAsync(postgres, ("Sites:SessionIdleSeconds", "3600"));
        var owner = await OwnerAsync(app, fresh: ["/admin"]);
        var (visitor, passkey) = await RegisteredAsync(app, owner);
        app.Time.Advance(TimeSpan.FromMinutes(6));

        var notes = await ThroughAsync(owner, visitor.GetAsync("/notes", Cancel));
        var admin = await visitor.GetAsync("/admin/users", Cancel);
        var call = await visitor.PostAsync("/admin", new StringContent("x"), Cancel);
        var near = await ThroughAsync(owner, visitor.GetAsync("/administrator", Cancel));

        Assert.Equal(HttpStatusCode.OK, notes.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, admin.StatusCode);
        Assert.Equal("/.dalan/passkey?r=%2Fadmin%2Fusers&fresh=1", admin.Headers.Location!.OriginalString);
        Assert.Equal("fresh_passkey_required", call.SiteError());
        Assert.Equal(HttpStatusCode.OK, near.StatusCode);
        // A new check opens it again.
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(visitor, passkey)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ThroughAsync(owner, visitor.GetAsync("/admin/users", Cancel))).StatusCode);
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "AGT-19")]
    public void AGT19_agent_reads_the_passkey_commands()
    {
        var on = CommandLine.Parse(["passkey", "on", "Vault", "--fresh", "/admin,/pay"]);
        Assert.Equal((CommandKind.Passkey, "on", "vault"), (on.Kind, on.Action, on.Site));
        Assert.Equal(["/admin", "/pay"], on.Fresh!);
        Assert.Null(CommandLine.Parse(["passkey", "link"]).Site);
        Assert.Equal("list", CommandLine.Parse(["passkey", "list"]).Action);
        Assert.Throws<AgentStopException>(() => CommandLine.Parse(["passkey", "off"]));
        Assert.Throws<AgentStopException>(() => CommandLine.Parse(["passkey", "link", "--fresh", "/a"]));
        Assert.Throws<AgentStopException>(() => CommandLine.Parse(["passkey", "on", "vault", "--fresh", "admin"]));
    }

    [Fact]
    [Trait("Rule", "AGT-19")]
    public async Task AGT19_on_link_and_reset_from_the_command_line()
    {
        await using var app = await StartAsync(postgres);
        var (builder, _, key) = await app.BuilderAsync();
        await app.Agent(key).SessionAsync("vault");
        var server = app.CreateClient();

        var on = await PasskeyCommands.RunAsync(server, key, CommandLine.Parse(["passkey", "on", "vault", "--fresh", "/admin"]));
        var link = await PasskeyCommands.RunAsync(server, key, CommandLine.Parse(["passkey", "link"]));
        using var passkey = new SoftAuthenticator();
        var token = link.Split('\n').Single(l => l.StartsWith("https://", StringComparison.Ordinal)).Trim().Split('#')[1];
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(app.Visitor("vault"), passkey, token)).StatusCode);
        var list = await PasskeyCommands.RunAsync(server, key, CommandLine.Parse(["passkey", "list"]));
        var reset = await PasskeyCommands.RunAsync(server, key, CommandLine.Parse(["passkey", "reset"]));

        Assert.Contains($"Only you can open https://vault.{Domain}", on);
        var site = (await builder.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites")[0];
        Assert.Equal("passkey", site.GetProperty("login_mode").GetString());
        Assert.Equal("/admin", site.GetProperty("fresh")[0].GetString());
        Assert.Contains($"https://vault.{Domain}/.dalan/passkey/register#", link);
        Assert.Contains("iPhone", list);
        Assert.Contains("Removed 1 passkey(s)", reset);
        Assert.Contains($"https://vault.{Domain}/.dalan/passkey/register#", reset);
        Assert.Equal(0, (await builder.GetFromJsonAsync<JsonElement>("/api/sites/passkeys", Cancel)).GetProperty("passkeys").GetArrayLength());
        var off = await PasskeyCommands.RunAsync(server, key, CommandLine.Parse(["passkey", "off", "vault"]));
        Assert.Contains("open to everyone again", off);
        await Assert.ThrowsAsync<AgentStopException>(() => PasskeyCommands.RunAsync(server, key, CommandLine.Parse(["passkey", "on", "nosuch"])));
    }

    [Fact]
    [Trait("Rule", "SITE-37")]
    public async Task SITE37_the_site_learns_the_owner_and_when_the_passkey_was_checked()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (visitor, passkey) = await RegisteredAsync(app, owner);
        using var forged = new HttpRequestMessage(HttpMethod.Get, "/notes");
        forged.Headers.Add("X-Dalan-User", "admin");
        forged.Headers.Add("X-Dalan-Name", "Admin");
        forged.Headers.Add("X-Dalan-Auth-Time", "1");

        var page = visitor.SendAsync(forged, Cancel);
        var request = Assert.Single(await owner.Agent.PollAsync(owner.Session));
        await owner.Agent.AnswerAsync(owner.Session, request.GetProperty("id").GetInt64(), 200, "ok");

        Assert.Equal(HttpStatusCode.OK, (await page).StatusCode);
        var headers = request.GetProperty("headers");
        var subject = Assert.Single(headers.GetProperty("X-Dalan-User").EnumerateArray()).GetString();
        Assert.False(string.IsNullOrEmpty(subject));
        Assert.NotEqual("admin", subject);
        Assert.Equal("Builder", Uri.UnescapeDataString(Assert.Single(headers.GetProperty("X-Dalan-Name").EnumerateArray()).GetString()!));
        var checkedAt = long.Parse(Assert.Single(headers.GetProperty("X-Dalan-Auth-Time").EnumerateArray()).GetString()!, CultureInfo.InvariantCulture);
        Assert.Equal(app.Time.GetUtcNow().ToUnixTimeSeconds(), checkedAt);
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-37")]
    [Trait("Rule", "CON-467")]
    public async Task CON467_every_kind_of_request_carries_the_passkey_time_and_the_one_after_passkey_off_does_not()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (visitor, passkey) = await RegisteredAsync(app, owner);
        var checkedAt = app.Time.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

        // What the console's page sends: the page, a file, an event stream, a POST, an upload.
        Assert.Equal(checkedAt, await TimeSentAsync(new(HttpMethod.Get, "/")));
        Assert.Equal(checkedAt, await TimeSentAsync(new(HttpMethod.Get, "/static/app.css")));
        using var stream = new HttpRequestMessage(HttpMethod.Get, "/sse/chat?sid=1");
        stream.Headers.Accept.ParseAdd("text/event-stream");
        Assert.Equal(checkedAt, await TimeSentAsync(stream));
        Assert.Equal(checkedAt, await TimeSentAsync(new(HttpMethod.Post, "/api/settings") { Content = JsonContent.Create(new { x = 1 }) }));
        Assert.Equal(checkedAt, await TimeSentAsync(new(HttpMethod.Post, "/api/upload?name=p.png") { Content = new ByteArrayContent(new byte[300_000]) }));

        await PasskeyCommands.RunAsync(app.CreateClient(), owner.Key, CommandLine.Parse(["passkey", "off", "vault"]));

        Assert.Null(await TimeSentAsync(new(HttpMethod.Get, "/")));
        Assert.Null(await TimeSentAsync(new(HttpMethod.Post, "/api/settings") { Content = JsonContent.Create(new { x = 1 }) }));
        passkey.Dispose();

        // The passkey time the site gets, or null. The visitor always sends its own, which must never arrive.
        async Task<string?> TimeSentAsync(HttpRequestMessage message)
        {
            message.Headers.Add("X-Dalan-Auth-Time", "1");
            if (message.Method == HttpMethod.Post) message.Headers.Add("Origin", Vault);
            var page = visitor.SendAsync(message, Cancel);
            var request = Assert.Single(await owner.Agent.PollAsync(owner.Session));
            await owner.Agent.AnswerAsync(owner.Session, request.GetProperty("id").GetInt64(), 200, "ok");
            Assert.Equal(HttpStatusCode.OK, (await page).StatusCode);
            return request.GetProperty("headers").TryGetProperty("X-Dalan-Auth-Time", out var sent)
                ? Assert.Single(sent.EnumerateArray()).GetString()
                : null;
        }
    }

    private const string Issuer = "https://dalanet.ir";

    /// <summary>
    /// SITE-39: "Add this device" on the passkey page: the visitor's browser goes to Dalan's authorize step, where
    /// <paramref name="dalan"/> (a Dalan session in the same browser) answers. Returns the authorize answer and the browser.
    /// </summary>
    private static async Task<(HttpResponseMessage Answer, HttpClient Visitor, Uri Authorize)> AddThisDeviceAsync(DalanApp app, HttpClient dalan)
    {
        var visitor = app.Visitor("vault");
        var start = await visitor.GetAsync("/.dalan/passkey/add?r=%2Fnotes", Cancel);
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        var authorize = start.Headers.Location!;
        Assert.StartsWith(Issuer + "/oauth/authorize?", authorize.ToString());
        Assert.Contains("redirect_uri=" + Uri.EscapeDataString($"{Vault}/.dalan/callback"), authorize.Query);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize")
        {
            Content = JsonContent.Create(new { query = authorize.Query, answer = (string?)null, email = false }),
        };
        request.Headers.Add("Origin", "https://localhost");
        return (await dalan.SendAsync(request, Cancel), visitor, authorize);
    }

    [Fact]
    [Trait("Rule", "SITE-39")]
    public async Task SITE39_the_owner_adds_this_device_through_the_dalan_login()
    {
        await using var app = await StartAsync(postgres, ("Admin:SiteUrl", Issuer));
        var owner = await OwnerAsync(app);

        var (answer, visitor, _) = await AddThisDeviceAsync(app, owner.Builder);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        // No consent screen for the owner: straight back to the site.
        var back = new Uri((await JsonOf(answer)).GetProperty("redirect").GetString()!);
        Assert.Equal($"{Vault}/.dalan/callback", back.GetLeftPart(UriPartial.Path));

        var callback = await visitor.GetAsync(back.PathAndQuery, Cancel);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        var register = callback.Headers.Location!.OriginalString;
        Assert.StartsWith("/.dalan/passkey/register?r=%2Fnotes#", register);
        // Only the link: no Dalan login cookie on the site.
        Assert.DoesNotContain(callback.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
            c => c.StartsWith("__Host-dalan_login=", StringComparison.Ordinal));
        Assert.Equal(1, await AuditCountAsync(app, "site.passkey.link"));

        // SITE-56: the add page opens the system window at once; a passkey the browser already has logs in instead.
        var html = await (await OpenAsync(visitor, "/.dalan/passkey/register?r=%2Fnotes", "en")).Content.ReadAsStringAsync(Cancel);
        Assert.Contains("Add a passkey for this device", html);
        Assert.Contains("""<main data-kind="register" data-mark="0" data-login="1" data-add="1">""", html);
        Assert.DoesNotContain("I have a passkey on another device", html);

        using var passkey = new SoftAuthenticator();
        var done = await RegisterAsync(visitor, passkey, register[(register.IndexOf('#') + 1)..]);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        // SITE-54: next time this browser is asked for the passkey at once.
        Assert.Contains(done.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-dalan_passkey_device=1", StringComparison.Ordinal));
        var reached = await ThroughAsync(owner, visitor.GetAsync("/notes", Cancel), "secret notes");
        Assert.Equal("secret notes", await reached.Content.ReadAsStringAsync(Cancel));
    }

    [Fact]
    [Trait("Rule", "SITE-60")]
    [Trait("Rule", "SITE-39")]
    public async Task SITE60_once_the_owner_has_a_passkey_dalans_login_adds_no_device()
    {
        await using var app = await StartAsync(postgres, ("Admin:SiteUrl", Issuer));
        var owner = await OwnerAsync(app);
        // A Dalan login started before the first passkey...
        var (answer, early, _) = await AddThisDeviceAsync(app, owner.Builder);
        var back = new Uri((await JsonOf(answer)).GetProperty("redirect").GetString()!);
        var (_, phone) = await RegisteredAsync(app, owner);

        // ...comes back to a closed door, and a new one does not open.
        var callback = await early.GetAsync(back.PathAndQuery, Cancel);
        var add = await app.Visitor("vault").GetAsync("/.dalan/passkey/add?r=%2Fnotes", Cancel);
        var link = await owner.Builder.PostAsJsonAsync("/api/sites/passkeys/links", new { site = "vault" }, Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, callback.StatusCode);
        Assert.Equal("passkey_proof_required", callback.Headers.GetValues("Dalan-Error").Single());
        Assert.Equal(HttpStatusCode.Forbidden, add.StatusCode);
        var page = await add.Content.ReadAsStringAsync(Cancel);
        Assert.True(page.Contains("Add a device", StringComparison.Ordinal) || page.Contains("افزودن دستگاه", StringComparison.Ordinal), page);
        Assert.Equal(HttpStatusCode.Forbidden, link.StatusCode);
        Assert.Equal("passkey_proof_required", await link.ErrorCodeAsync());
        Assert.Equal(2, await AuditCountAsync(app, "site.passkey.link_refused"));
        // The passkey itself still opens the site.
        var visitor = app.Visitor("vault");
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(visitor, phone)).StatusCode);
        Assert.Equal("ok", await (await ThroughAsync(owner, visitor.GetAsync("/notes", Cancel))).Content.ReadAsStringAsync(Cancel));
        phone.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-41")]
    public async Task SITE41_another_user_cannot_add_a_passkey()
    {
        await using var app = await StartAsync(postgres, ("Admin:SiteUrl", Issuer));
        var owner = await OwnerAsync(app);
        var (stranger, _) = await app.LoginAsync("Stranger");

        var (answer, _, _) = await AddThisDeviceAsync(app, stranger);

        Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
        Assert.Equal("owner_only", await answer.ErrorCodeAsync());
        Assert.Equal(0, await AuditCountAsync(app, "site.passkey.link"));
        await AgentGotNothingAsync(owner);
    }

    [Fact]
    [Trait("Rule", "SITE-41")]
    public async Task SITE41_an_old_dalan_login_must_log_in_again()
    {
        await using var app = await StartAsync(postgres, ("Admin:SiteUrl", Issuer));
        var owner = await OwnerAsync(app);
        app.Time.Advance(TimeSpan.FromMinutes(6));

        var (answer, _, authorize) = await AddThisDeviceAsync(app, owner.Builder);
        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
        Assert.Equal("fresh_login_required", await answer.ErrorCodeAsync());

        // After a new login in this browser it goes on.
        var login = await owner.Builder.PostAsJsonAsync("/api/dev/login", new { phone = await PhoneOfAsync(app, owner.UserId), name = "Builder" }, Cancel);
        login.EnsureSuccessStatusCode();
        using var again = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize")
        {
            Content = JsonContent.Create(new { query = authorize.Query, answer = (string?)null, email = false }),
        };
        again.Headers.Add("Origin", "https://localhost");
        var redirect = await owner.Builder.SendAsync(again, Cancel);
        Assert.Equal(HttpStatusCode.OK, redirect.StatusCode);
        Assert.True((await JsonOf(redirect)).TryGetProperty("redirect", out _));
    }

    private static Task<string> PhoneOfAsync(DalanApp app, long userId) =>
        PostgresServer.ScalarAsync<string>(app.ConnectionString, $"SELECT phone FROM identity.users WHERE id = {userId}");

    [Fact]
    [Trait("Rule", "SITE-42")]
    public async Task SITE42_the_page_names_a_passkey_that_is_already_there()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        using var passkey = (await RegisteredAsync(app, owner)).Passkey;

        // The browser learns the passkeys the owner has, so a password manager that holds one refuses a second.
        var token = await LinkAsync(owner.Builder, app: app);
        var options = await JsonOf(await PostAsync(app.Visitor("vault"), "/.dalan/passkey/register/options", new { token }));
        Assert.Single(options.GetProperty("excludeCredentials").EnumerateArray());

        // On a site not in mode passkey (a link from a bot), that refusal (InvalidStateError) has its own message on the page;
        // in mode passkey the page logs in with it instead (SITE-56, tests/client-e2e/passkey.spec.ts).
        await SetModeAsync(owner.Builder, "vault", "off");
        var page = await (await OpenAsync(app.Visitor("vault"), "/.dalan/passkey/register", "en")).Content.ReadAsStringAsync(Cancel);
        Assert.Contains("data-login=\"0\"", page);
        Assert.Contains("\"InvalidStateError\"", page);
        Assert.Contains("This password manager already has a passkey of yours.", page);
    }

    [Fact]
    [Trait("Rule", "SITE-59")]
    public async Task SITE59_the_add_page_has_the_hidden_Windows_Hello_hint_and_the_login_page_not()
    {
        await using var app = await StartAsync(postgres);
        await OwnerAsync(app);

        var add = await (await OpenAsync(app.Visitor("vault"), "/.dalan/passkey/register", "en")).Content.ReadAsStringAsync(Cancel);
        var login = await (await app.Visitor("vault").GetAsync("/.dalan/passkey", Cancel)).Content.ReadAsStringAsync(Cancel);

        Assert.Matches("<p id=\"hint\"[^>]* hidden>", add);
        Assert.Contains("Windows Hello", add);
        Assert.Contains("Sign-in options", add);
        Assert.Contains("Edge", add);
        Assert.DoesNotContain("id=\"hint\"", login);
    }

    [Fact]
    [Trait("Rule", "SITE-40")]
    public async Task SITE40_the_owner_hears_of_every_new_passkey()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);

        using var passkey = (await RegisteredAsync(app, owner, "5.6.7.8:1234")).Passkey;

        var notice = await PostgresServer.ScalarAsync<string>(app.ConnectionString,
            $"SELECT title || ' ' || text FROM notification.inbox WHERE user_id = {owner.UserId} ORDER BY id DESC LIMIT 1");
        Assert.Contains("vault", notice);
        Assert.Contains("iPhone", notice);
        Assert.Contains("5.6.7.8", notice);
    }

    private static Task<HttpResponseMessage> LockAsync(HttpClient builder, string proof, string tunnel, string site = "vault") =>
        builder.PostAsJsonAsync("/api/sites/console/lock", new { site, proof, tunnel }, Cancel);

    private static Task<HttpResponseMessage> OpenLockedAsync(HttpClient agent, string? tunnel, string site = "vault") =>
        agent.PostAsJsonAsync("/api/tunnel/sessions", new
        {
            sites = new[] { site },
            locks = tunnel is null ? null : new Dictionary<string, string> { [site] = tunnel },
        }, Cancel);

    [Fact]
    [Trait("Rule", "SITE-60")]
    [Trait("Rule", "SITE-31")]
    public async Task SITE60_the_computers_proof_makes_a_short_link_with_a_terminal_qr()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        using var phone = (await RegisteredAsync(app, owner)).Passkey;
        await ProvenAsync(app, owner.Builder);

        var wrong = await owner.Builder.PostAsJsonAsync("/api/sites/passkeys/links", new { site = "vault", proof = "another-computer-proof-0123" }, Cancel);
        var made = await owner.Builder.PostAsJsonAsync("/api/sites/passkeys/links", new { site = "vault", proof = Proof }, Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        Assert.Equal("passkey_proof_required", await wrong.ErrorCodeAsync());
        Assert.Equal(HttpStatusCode.Created, made.StatusCode);
        var link = await JsonOf(made);
        Assert.Equal(app.Time.GetUtcNow().AddMinutes(5), link.GetProperty("expires_at").GetDateTimeOffset());
        Assert.Contains("█", link.GetProperty("qr").GetString());
        var url = link.GetProperty("url").GetString()!;
        app.Time.Advance(TimeSpan.FromMinutes(6));
        using var late = new SoftAuthenticator();
        Assert.Equal("link_used_or_expired", await (await RegisterAsync(app.Visitor("vault"), late, url[(url.IndexOf('#') + 1)..])).ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "SITE-61")]
    public async Task SITE61_the_device_page_needs_the_passkey_and_shows_a_qr_of_a_five_minute_link()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (phone, passkey) = await RegisteredAsync(app, owner);
        var stranger = app.Visitor("vault", "9.9.9.9:1");

        var away = await stranger.GetAsync("/.dalan/passkey/device", Cancel);
        var refused = await PostAsync(stranger, "/.dalan/passkey/device", new { });
        var page = await OpenAsync(phone, "/.dalan/passkey/device?r=%2F", "en");
        var made = await PostAsync(phone, "/.dalan/passkey/device", new { });

        Assert.Equal(HttpStatusCode.Redirect, away.StatusCode);
        Assert.Equal("/.dalan/passkey?r=%2F.dalan%2Fpasskey%2Fdevice", away.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal("passkey_required", await refused.ErrorCodeAsync());
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync(Cancel);
        Assert.Contains("Add a device", html);
        Assert.Contains("Approve a computer", html);
        // The real script (device.js) is in the page, and the toast every action ends in.
        Assert.Contains("/.dalan/passkey/approve", html);
        Assert.Contains("id=\"toast\"", html);
        Assert.Contains("frame-ancestors 'none'", page.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal(HttpStatusCode.OK, made.StatusCode);
        var link = await JsonOf(made);
        Assert.StartsWith($"{Vault}/.dalan/passkey/register#", link.GetProperty("url").GetString());
        Assert.StartsWith("<svg", link.GetProperty("svg").GetString()!.TrimStart());
        Assert.Equal(app.Time.GetUtcNow().AddMinutes(5), link.GetProperty("expires_at").GetDateTimeOffset());
        // The desktop scans it and has its own passkey.
        var url = link.GetProperty("url").GetString()!;
        using var desktop = new SoftAuthenticator();
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(app.Visitor("vault", "5.6.7.9:2"), desktop, url[(url.IndexOf('#') + 1)..])).StatusCode);
        Assert.Equal(2, (await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites/passkeys", Cancel)).GetProperty("passkeys").GetArrayLength());
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            "SELECT count(*) FROM admin.audit_log WHERE action = 'site.passkey.link' AND detail LIKE '%device page'"));
        passkey.Dispose();
    }

    [Fact]
    [Trait("Rule", "SITE-62")]
    public async Task SITE62_the_console_stays_on_its_computer_and_a_new_one_needs_a_passkeys_approval()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        const string pc = "pc-proof-0123456789abcdef", newPc = "new-pc-proof-0123456789abc";

        // The first lock, with no passkey yet, is free.
        var first = await LockAsync(owner.Builder, pc, "pc-tunnel-0123456789abcd");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.True((await JsonOf(first)).GetProperty("locked").GetBoolean());
        Assert.True((await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites")[0].GetProperty("locked").GetBoolean());
        var none = await OpenLockedAsync(owner.Agent, null);
        Assert.Equal(HttpStatusCode.Forbidden, none.StatusCode);
        Assert.Equal("console_locked", await none.ErrorCodeAsync());
        Assert.Equal(HttpStatusCode.OK, (await OpenLockedAsync(owner.Agent, "pc-tunnel-0123456789abcd")).StatusCode);

        // Another computer gets a code, the same one while it waits, and its tunnel is refused.
        var asked = await JsonOf(await LockAsync(owner.Builder, newPc, "new-tunnel-0123456789abcd"));
        var again = await LockAsync(owner.Builder, newPc, "new-tunnel-0123456789abcd");
        Assert.Equal(HttpStatusCode.Accepted, again.StatusCode);
        var code = asked.GetProperty("code").GetString()!;
        Assert.Matches("^[0-9]{6}$", code);
        Assert.Equal(code, (await JsonOf(again)).GetProperty("code").GetString());
        Assert.Equal($"{Vault}/.dalan/passkey/device", asked.GetProperty("approve_url").GetString());
        Assert.Equal("console_locked", await (await OpenLockedAsync(owner.Agent, "new-tunnel-0123456789abcd")).ErrorCodeAsync());

        // The phone has the passkey (made with the old computer's proof) and approves the new computer.
        var link = await owner.Builder.PostAsJsonAsync("/api/sites/passkeys/links", new { site = "vault", proof = pc }, Cancel);
        var url = (await JsonOf(link)).GetProperty("url").GetString()!;
        var phone = app.Visitor("vault");
        using var passkey = new SoftAuthenticator();
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(phone, passkey, url[(url.IndexOf('#') + 1)..])).StatusCode);
        var stranger = await PostAsync(app.Visitor("vault", "9.9.9.9:1"), "/.dalan/passkey/approve", new { code });
        var wrong = await PostAsync(phone, "/.dalan/passkey/approve", new { code = code == "000000" ? "000001" : "000000" });
        var approved = await PostAsync(phone, "/.dalan/passkey/approve", new { code });

        Assert.Equal(HttpStatusCode.Unauthorized, stranger.StatusCode);
        Assert.Equal("code_not_found", await wrong.ErrorCodeAsync());
        Assert.Equal("vault", (await JsonOf(approved)).GetProperty("site").GetString());
        Assert.True((await JsonOf(await LockAsync(owner.Builder, newPc, "new-tunnel-0123456789abcd"))).GetProperty("locked").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await OpenLockedAsync(owner.Agent, "new-tunnel-0123456789abcd")).StatusCode);
        Assert.Equal("console_locked", await (await OpenLockedAsync(owner.Agent, "pc-tunnel-0123456789abcd")).ErrorCodeAsync());
        // The old computer's proof makes no link any more; only the hashes are kept.
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.Builder.PostAsJsonAsync("/api/sites/passkeys/links", new { site = "vault", proof = pc }, Cancel)).StatusCode);
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM sites.console_locks WHERE proof_hash = convert_to('{newPc}', 'UTF8')"));
        Assert.Equal(2, await AuditCountAsync(app, "site.console.lock"));
    }
    [Fact]
    [Trait("Rule", "SITE-63")]
    public async Task SITE63_the_owners_devices_are_listed_and_revoked_on_the_sites_own_address()
    {
        await using var app = await StartAsync(postgres);
        var owner = await OwnerAsync(app);
        var (phone, passkey) = await RegisteredAsync(app, owner);
        var (desktop, second) = await RegisteredAsync(app, owner, "5.6.7.9:2");
        var stranger = app.Visitor("vault", "9.9.9.9:1");
        var ids = (await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites/passkeys", Cancel)).GetProperty("passkeys")
            .EnumerateArray().Select(p => p.GetProperty("id").GetInt64()).ToArray();

        var listed = await phone.GetAsync("/.dalan/passkey/devices", Cancel);
        var away = await stranger.GetAsync("/.dalan/passkey/devices", Cancel);
        var awayRevoke = await PostAsync(stranger, "/.dalan/passkey/revoke", new { id = ids[1] });
        var foreign = await PostAsync(phone, "/.dalan/passkey/revoke", new { id = ids[1] }, "https://evil.example");
        var own = await PostAsync(phone, "/.dalan/passkey/revoke", new { id = ids[0] });
        var none = await PostAsync(phone, "/.dalan/passkey/revoke", new { id = 999_999 });

        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        Assert.Equal("no-store", listed.Headers.CacheControl!.ToString());
        Assert.False(listed.Headers.Contains("Access-Control-Allow-Origin"));
        var text = await listed.Content.ReadAsStringAsync(Cancel);
        var devices = JsonElement.Parse(text).GetProperty("devices").EnumerateArray().ToArray();
        Assert.Equal(2, devices.Length);
        Assert.Equal([true, false], devices.Select(d => d.GetProperty("current").GetBoolean()));
        Assert.Equal("iPhone", devices[1].GetProperty("name").GetString());
        Assert.Equal(ids, devices.Select(d => d.GetProperty("id").GetInt64()));
        // Only what the list shows: no key, credential or handle.
        Assert.Equal(["created_at", "current", "id", "last_used_at", "name"], devices[0].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(HttpStatusCode.Unauthorized, away.StatusCode);
        Assert.Equal("passkey_required", await away.ErrorCodeAsync());
        Assert.Equal("passkey_required", await awayRevoke.ErrorCodeAsync());
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal("this_device", await own.ErrorCodeAsync());
        Assert.Equal("passkey_not_found", await none.ErrorCodeAsync());
        Assert.Equal(0, await AuditCountAsync(app, "site.passkey.revoke"));

        // The phone revokes the desktop: gone, its session ends at once, and the audit log has it.
        var revoked = await PostAsync(phone, "/.dalan/passkey/revoke", new { id = ids[1] });
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Single((await owner.Builder.GetFromJsonAsync<JsonElement>("/api/sites/passkeys", Cancel)).GetProperty("passkeys").EnumerateArray());
        Assert.Equal(HttpStatusCode.Unauthorized, (await desktop.GetAsync("/.dalan/passkey/devices", Cancel)).StatusCode);
        Assert.Equal(1, await AuditCountAsync(app, "site.passkey.revoke"));
        passkey.Dispose();
        second.Dispose();
    }
}
