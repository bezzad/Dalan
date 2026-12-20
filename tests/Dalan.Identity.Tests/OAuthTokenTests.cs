using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dalan.Identity.Data;
using Dalan.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using static Dalan.Identity.Tests.Http;
using static Dalan.Identity.Tests.OAuth;

namespace Dalan.Identity.Tests;

/// <summary>
/// AUTH-61 claims, AUTH-70 the policy claim, AUTH-62 refresh tokens, AUTH-63 revocation and account changes: what a client
/// gets, for how long, and when it stops.
/// </summary>
public class OAuthTokenTests(PostgresServer postgres)
{
    private const string PolicyName = Issuer + "/policy";

    // ---- AUTH-61 claims ----

    [Fact]
    [Trait("Rule", "AUTH-61")]
    public async Task AUTH61_the_id_token_has_the_standard_claims_and_checks_only_with_its_issuer_and_audience()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var browser = await app.LoginBySmsAsync("09121230061");
        var started = app.Time.GetUtcNow().ToUnixTimeSeconds();

        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(nonce: "n-61")), secret);
        var idToken = tokens.GetProperty("id_token").GetString()!;
        var keys = new JsonWebKeySet(await NoJar(app).GetStringAsync("/oauth/jwks", Cancel)).GetSigningKeys();
        var right = await CheckAsync(idToken, keys, Issuer, "shop");
        var otherIssuer = await CheckAsync(idToken, keys, "https://evil.example", "shop");
        var otherAudience = await CheckAsync(idToken, keys, Issuer, "blog");
        var claims = Claims(idToken);

        Assert.True(right.IsValid, right.Exception?.Message);
        Assert.False(otherIssuer.IsValid);
        Assert.False(otherAudience.IsValid);
        Assert.Equal(Issuer, claims.GetProperty("iss").GetString());
        Assert.Equal("shop", claims.GetProperty("aud").GetString());
        Assert.Matches("^[A-Za-z0-9_-]{43}$", claims.GetProperty("sub").GetString());
        Assert.Equal("n-61", claims.GetProperty("nonce").GetString());
        Assert.Equal(started, claims.GetProperty("iat").GetInt64());
        Assert.Equal(started + 600, claims.GetProperty("exp").GetInt64());
        Assert.Equal(started, claims.GetProperty("auth_time").GetInt64());
        Assert.Equal($"{Issuer}/acr/any-supported-method", claims.GetProperty("acr").GetString());
        Assert.Equal(["sms"], claims.GetProperty("amr").EnumerateArray().Select(v => v.GetString()));
        // One audience only, so no azp.
        Assert.False(claims.TryGetProperty("azp", out _));
    }

    [Fact]
    [Trait("Rule", "AUTH-61")]
    public async Task AUTH61_the_access_token_is_opaque_and_works_only_at_userinfo()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();

        var tokens = await TokensAsync(app, await CodeAsync(browser, Query()), secret);
        var accessToken = tokens.GetProperty("access_token").GetString()!;
        var withAccess = await UserInfoAsync(app, accessToken);
        var withIdToken = await UserInfoAsync(app, tokens.GetProperty("id_token").GetString()!);

        Assert.Matches("^[A-Za-z0-9_-]{43}$", accessToken);
        Assert.DoesNotContain('.', accessToken);
        Assert.Equal(HttpStatusCode.OK, withAccess.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withIdToken.StatusCode);
        // Kept only as its SHA-256.
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM identity.oauth_tokens WHERE token_hash = sha256(convert_to('{accessToken}', 'UTF8'))"));
    }

    [Fact]
    [Trait("Rule", "AUTH-61")]
    [Trait("Rule", "AUTH-43")]
    public async Task AUTH61_the_phone_needs_its_scope_the_apps_switch_and_the_tick()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync("Sara", "09121230062");
        var query = Query(scope: "openid phone");

        // The app's switch is off: nothing is asked, nothing is given.
        var switchOff = (await JsonAsync(await AuthorizeAsync(browser, query))).GetProperty("consent");
        var offTokens = await TokensAsync(app, await CodeAsync(browser, query), secret);
        // On, but the tick is left off.
        var on = await SetPhoneAsync(owner, true);
        var again = query + "&prompt=consent";
        var asked = (await JsonAsync(await AuthorizeAsync(browser, again))).GetProperty("consent");
        var unticked = await TokensAsync(app, Params(await RedirectAsync(await AuthorizeAsync(browser, again, "allow")))["code"], secret);
        // On and ticked.
        var ticked = await TokensAsync(app, Params(await RedirectAsync(await PhoneAllowAsync(browser, again)))["code"], secret);
        var tickedClaims = Claims(ticked.GetProperty("id_token").GetString()!);
        var tickedInfo = await JsonAsync(await UserInfoAsync(app, ticked.GetProperty("access_token").GetString()!));
        // The switch turned off again: userinfo stops giving it at once.
        await SetPhoneAsync(owner, false);
        var afterOff = await (await UserInfoAsync(app, ticked.GetProperty("access_token").GetString()!)).Content.ReadAsStringAsync(Cancel);

        Assert.False(switchOff.GetProperty("ask_phone").GetBoolean());
        Assert.True(switchOff.GetProperty("phone").ValueKind == JsonValueKind.Null);
        Assert.Equal(HttpStatusCode.OK, on.StatusCode);
        Assert.True((await JsonAsync(on)).GetProperty("phone_allowed").GetBoolean());
        Assert.True(asked.GetProperty("ask_phone").GetBoolean());
        Assert.Equal("+989121230062", asked.GetProperty("phone").GetString());
        foreach (var text in new[] { offTokens.ToString(), Claims(offTokens.GetProperty("id_token").GetString()!).ToString(),
            unticked.ToString(), Claims(unticked.GetProperty("id_token").GetString()!).ToString(), afterOff })
        {
            Assert.DoesNotContain("9121230062", text, StringComparison.Ordinal);
            Assert.DoesNotContain("phone_number", text, StringComparison.Ordinal);
        }

        Assert.Equal("+989121230062", tickedClaims.GetProperty("phone_number").GetString());
        Assert.True(tickedClaims.GetProperty("phone_number_verified").GetBoolean());
        Assert.Equal("+989121230062", tickedInfo.GetProperty("phone_number").GetString());
        Assert.True(tickedInfo.GetProperty("phone_number_verified").GetBoolean());
        Assert.Equal("on off", string.Join(' ', await AuditAsync(app, "oauth.phone")));
    }

    [Fact]
    [Trait("Rule", "AUTH-61")]
    [Trait("Rule", "AUTH-63")]
    public async Task AUTH61_email_verified_is_dalans_proof_and_userinfo_shows_a_changed_contact_at_once()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var browser = await app.LoginByEmailAsync("sara@example.com");
        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(scope: "openid email"), email: true), secret);
        var accessToken = tokens.GetProperty("access_token").GetString()!;

        var proven = await JsonAsync(await UserInfoAsync(app, accessToken));
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            "UPDATE identity.users SET email = 'new@example.com', email_verified_at = NULL WHERE email = 'sara@example.com'");
        var changed = await JsonAsync(await UserInfoAsync(app, accessToken));

        Assert.True(proven.GetProperty("email_verified").GetBoolean());
        Assert.True(proven.GetProperty(PolicyName).GetProperty("email_verified").GetBoolean());
        Assert.Equal("new@example.com", changed.GetProperty("email").GetString());
        // A contact with no proof time is never "verified" (AUTH-48), in either claim.
        Assert.False(changed.GetProperty("email_verified").GetBoolean());
        Assert.False(changed.GetProperty(PolicyName).GetProperty("email_verified").GetBoolean());
    }

    // ---- AUTH-70 the policy claim ----

    [Fact]
    [Trait("Rule", "AUTH-70")]
    public async Task AUTH70_the_policy_claim_tells_what_was_met_never_the_number()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        await SetAsync(owner, "account-policy", new { account_policy = "VERIFIED_PHONE" });
        await SetAsync(owner, "method-policy", new { method_policy = "PHONE_AUTHENTICATION" });
        var browser = await app.LoginBySmsAsync("09121230070");

        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(scope: "openid")), secret);
        var claim = Claims(tokens.GetProperty("id_token").GetString()!).GetProperty(PolicyName);
        var accessToken = tokens.GetProperty("access_token").GetString()!;
        var info = await JsonAsync(await UserInfoAsync(app, accessToken));
        await SetAsync(owner, "account-policy", new { account_policy = "VERIFIED_EMAIL" });
        var later = (await JsonAsync(await UserInfoAsync(app, accessToken))).GetProperty(PolicyName);

        Assert.Equal(
            """{"account_requirement":"VERIFIED_PHONE","account_satisfied":true,"authentication_requirement":"PHONE_AUTHENTICATION","authentication_satisfied":true,"email_verified":false,"phone_verified":true}""",
            claim.GetRawText());
        Assert.Equal(claim.GetRawText(), info.GetProperty(PolicyName).GetRawText());
        Assert.DoesNotContain("9121230070", tokens.ToString() + Claims(tokens.GetProperty("id_token").GetString()!) + info, StringComparison.Ordinal);
        // Userinfo answers from the client and the account as they are now.
        Assert.Equal("VERIFIED_EMAIL", later.GetProperty("account_requirement").GetString());
        Assert.False(later.GetProperty("account_satisfied").GetBoolean());
    }

    [Fact]
    [Trait("Rule", "AUTH-70")]
    public async Task AUTH70_discovery_lists_the_claims_the_scopes_and_the_new_endpoints()
    {
        await using var app = await StartSitesAsync(postgres);

        var discovery = await NoJar(app).GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", Cancel);
        string[] List(string name) => [.. discovery.GetProperty(name).EnumerateArray().Select(v => v.GetString()!)];

        Assert.Equal(["openid", "profile", "email", "phone", "offline_access"], List("scopes_supported"));
        Assert.Equal(["authorization_code", "refresh_token"], List("grant_types_supported"));
        foreach (var claim in new[] { "iss", "sub", "aud", "exp", "iat", "nonce", "auth_time", "acr", "amr", "email", "email_verified",
            "phone_number", "phone_number_verified", PolicyName })
        {
            Assert.Contains(claim, List("claims_supported"));
        }

        Assert.Equal($"{Issuer}/oauth/revoke", discovery.GetProperty("revocation_endpoint").GetString());
        Assert.Equal(["client_secret_basic", "client_secret_post", "none"], List("revocation_endpoint_auth_methods_supported"));
    }

    // ---- AUTH-62 refresh tokens ----

    [Fact]
    [Trait("Rule", "AUTH-62")]
    public async Task AUTH62_no_refresh_token_without_offline_access()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();

        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(scope: "openid profile")), secret);

        Assert.False(tokens.TryGetProperty("refresh_token", out _));
    }

    [Fact]
    [Trait("Rule", "AUTH-62")]
    public async Task AUTH62_refresh_rotates_and_keeps_the_login_it_is_not_a_fresh_login()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var browser = await app.LoginBySmsAsync("09121230063");
        var first = await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope, nonce: "n-62")), secret);
        var firstClaims = Claims(first.GetProperty("id_token").GetString()!);

        app.Time.Advance(TimeSpan.FromHours(1));
        var refreshed = await RefreshAsync(app, first.GetProperty("refresh_token").GetString()!, secret);
        var body = await JsonAsync(refreshed);
        var claims = Claims(body.GetProperty("id_token").GetString()!);
        var info = await UserInfoAsync(app, body.GetProperty("access_token").GetString()!);

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.Equal("no-store", refreshed.Headers.CacheControl?.ToString());
        Assert.NotEqual(first.GetProperty("refresh_token").GetString(), body.GetProperty("refresh_token").GetString());
        Assert.Equal(OfflineScope, body.GetProperty("scope").GetString());
        Assert.Equal(firstClaims.GetProperty("auth_time").GetInt64(), claims.GetProperty("auth_time").GetInt64());
        Assert.Equal(firstClaims.GetProperty("acr").GetString(), claims.GetProperty("acr").GetString());
        Assert.Equal(firstClaims.GetProperty("amr").GetRawText(), claims.GetProperty("amr").GetRawText());
        Assert.Equal(firstClaims.GetProperty("sub").GetString(), claims.GetProperty("sub").GetString());
        Assert.Equal(firstClaims.GetProperty("iat").GetInt64() + 3600, claims.GetProperty("iat").GetInt64());
        Assert.False(claims.TryGetProperty("nonce", out _));
        Assert.Equal(HttpStatusCode.OK, info.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-62")]
    public async Task AUTH62_a_used_refresh_token_again_ends_the_whole_family()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var first = await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret);
        var r1 = first.GetProperty("refresh_token").GetString()!;
        var second = await JsonAsync(await RefreshAsync(app, r1, secret));
        var r2 = second.GetProperty("refresh_token").GetString()!;

        var replay = await RefreshAsync(app, r1, secret);
        var afterReplay = await RefreshAsync(app, r2, secret);
        var access = await UserInfoAsync(app, second.GetProperty("access_token").GetString()!);
        var firstAccess = await UserInfoAsync(app, first.GetProperty("access_token").GetString()!);

        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(replay));
        Assert.Equal(HttpStatusCode.BadRequest, afterReplay.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(afterReplay));
        Assert.Equal(HttpStatusCode.Unauthorized, access.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, firstAccess.StatusCode);
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_refresh_tokens"));
    }

    [Fact]
    [Trait("Rule", "AUTH-62")]
    public async Task AUTH62_a_reused_code_ends_its_refresh_tokens_too()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var code = await CodeAsync(browser, Query(scope: OfflineScope));
        var first = await TokensAsync(app, code, secret);

        await TokenAsync(app, code, secret);
        var refreshed = await RefreshAsync(app, first.GetProperty("refresh_token").GetString()!, secret);

        Assert.Equal(HttpStatusCode.BadRequest, refreshed.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(refreshed));
    }

    [Theory]
    [Trait("Rule", "AUTH-62")]
    [Trait("Rule", "AUTH-57")]
    [Trait("Rule", "AUTH-63")]
    [InlineData("phone_removed")]
    [InlineData("phone_unverified")]
    [InlineData("stronger_account_policy")]
    [InlineData("stronger_method_policy")]
    public async Task AUTH62_refresh_checks_the_policies_and_the_account_again(string change)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        await SetAsync(owner, "account-policy", new { account_policy = "VERIFIED_PHONE" });
        var (browser, userId) = await app.LoginAsync();
        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret);

        switch (change)
        {
            case "phone_removed":
                // Every account keeps a phone or an email.
                await PostgresServer.ExecuteAsync(app.ConnectionString, $"""
                    UPDATE identity.users SET email = 'u{userId}@example.com', email_verified_at = now(), phone = NULL, phone_verified_at = NULL
                    WHERE id = {userId}
                    """);
                break;
            case "phone_unverified":
                await PostgresServer.ExecuteAsync(app.ConnectionString, $"UPDATE identity.users SET phone_verified_at = NULL WHERE id = {userId}");
                break;
            case "stronger_account_policy":
                await SetAsync(owner, "account-policy", new { account_policy = "VERIFIED_EMAIL_AND_PHONE" });
                break;
            default:
                await SetAsync(owner, "method-policy", new { method_policy = "PHONE_AUTHENTICATION" });
                break;
        }

        var refreshed = await RefreshAsync(app, tokens.GetProperty("refresh_token").GetString()!, secret);

        Assert.Equal(HttpStatusCode.BadRequest, refreshed.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(refreshed));
    }

    [Fact]
    [Trait("Rule", "AUTH-62")]
    public async Task AUTH62_a_wider_scope_is_refused_and_keeps_the_token_a_narrower_one_works()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret);
        var refresh = tokens.GetProperty("refresh_token").GetString()!;

        var wider = await RefreshAsync(app, refresh, secret, scope: "openid profile email offline_access");
        var narrower = await RefreshAsync(app, refresh, secret, scope: "offline_access");
        var body = await JsonAsync(narrower);

        Assert.Equal(HttpStatusCode.BadRequest, wider.StatusCode);
        Assert.Equal("invalid_scope", await ErrorCodeAsync(wider));
        Assert.Equal(HttpStatusCode.OK, narrower.StatusCode);
        Assert.Equal("offline_access", body.GetProperty("scope").GetString());
        // Without openid there is no ID token; the new refresh token keeps the first login's scopes.
        Assert.False(body.TryGetProperty("id_token", out _));
        var full = await JsonAsync(await RefreshAsync(app, body.GetProperty("refresh_token").GetString()!, secret));
        Assert.Equal(OfflineScope, full.GetProperty("scope").GetString());
    }

    [Fact]
    [Trait("Rule", "AUTH-62")]
    public async Task AUTH62_another_clients_token_is_refused_and_the_family_ends_after_its_days()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        (await owner.PostAsJsonAsync("/api/sites", new { name = "blog" }, Cancel)).EnsureSuccessStatusCode();
        var blogSecret = await TurnOnAsync(owner, "blog");
        var (browser, _) = await app.LoginAsync();
        var refresh = (await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret)).GetProperty("refresh_token").GetString()!;

        var byBlog = await RefreshAsync(app, refresh, blogSecret, client: "blog");
        var byShop = await JsonAsync(await RefreshAsync(app, refresh, secret));
        app.Time.Advance(TimeSpan.FromDays(29));
        var inTime = await JsonAsync(await RefreshAsync(app, byShop.GetProperty("refresh_token").GetString()!, secret));
        // Rotation never makes the family longer than Identity:OAuthRefreshDays from its login.
        app.Time.Advance(TimeSpan.FromDays(1).Add(TimeSpan.FromSeconds(1)));
        var late = await RefreshAsync(app, inTime.GetProperty("refresh_token").GetString()!, secret);

        Assert.Equal(HttpStatusCode.BadRequest, byBlog.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(byBlog));
        Assert.Equal(HttpStatusCode.BadRequest, late.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(late));
    }

    [Fact]
    [Trait("Rule", "AUTH-62")]
    public async Task AUTH62_a_wrong_secret_or_an_empty_token_is_refused()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var refresh = (await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret)).GetProperty("refresh_token").GetString()!;

        var wrongSecret = await RefreshAsync(app, refresh, "wrong");
        var empty = await RefreshAsync(app, "", secret);
        var stillGood = await RefreshAsync(app, refresh, secret);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongSecret.StatusCode);
        Assert.Equal("invalid_client", await ErrorCodeAsync(wrongSecret));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("invalid_request", await ErrorCodeAsync(empty));
        Assert.Equal(HttpStatusCode.OK, stillGood.StatusCode);
    }

    // ---- AUTH-63 revocation and account changes ----

    [Fact]
    [Trait("Rule", "AUTH-63")]
    public async Task AUTH63_revoking_a_refresh_token_ends_it_and_its_access_tokens()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret);
        var refresh = tokens.GetProperty("refresh_token").GetString()!;

        var revoked = await RevokeAsync(app, refresh, secret);
        var refreshed = await RefreshAsync(app, refresh, secret);
        var info = await UserInfoAsync(app, tokens.GetProperty("access_token").GetString()!);

        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(refreshed));
        Assert.Equal(HttpStatusCode.Unauthorized, info.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-63")]
    public async Task AUTH63_revoking_an_access_token_ends_only_it()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret);

        var revoked = await RevokeAsync(app, tokens.GetProperty("access_token").GetString()!, secret, hint: "access_token");
        var info = await UserInfoAsync(app, tokens.GetProperty("access_token").GetString()!);
        var refreshed = await RefreshAsync(app, tokens.GetProperty("refresh_token").GetString()!, secret);

        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, info.StatusCode);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-63")]
    public async Task AUTH63_revoke_answers_200_for_unknown_and_foreign_tokens_401_for_a_wrong_client()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        (await owner.PostAsJsonAsync("/api/sites", new { name = "blog" }, Cancel)).EnsureSuccessStatusCode();
        var blogSecret = await TurnOnAsync(owner, "blog");
        var (browser, _) = await app.LoginAsync();
        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret);
        var refresh = tokens.GetProperty("refresh_token").GetString()!;

        var unknown = await RevokeAsync(app, NewVerifier(), secret);
        var foreign = await RevokeAsync(app, refresh, blogSecret, client: "blog");
        var wrongClient = await RevokeAsync(app, refresh, "wrong");
        var noToken = await RevokeAsync(app, "", secret);
        var stillGood = await RefreshAsync(app, refresh, secret);

        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.OK, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongClient.StatusCode);
        Assert.Equal("invalid_client", await ErrorCodeAsync(wrongClient));
        Assert.StartsWith("Basic", wrongClient.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Equal("invalid_request", await ErrorCodeAsync(noToken));
        Assert.Equal(HttpStatusCode.OK, stillGood.StatusCode);
    }

    [Theory]
    [Trait("Rule", "AUTH-63")]
    [InlineData("consent_removed")]
    [InlineData("client_off")]
    [InlineData("suspended")]
    [InlineData("deleted")]
    public async Task AUTH63_an_account_or_client_change_ends_every_token_at_once(string change)
    {
        await using var app = await StartSitesAsync(postgres);
        var (admin, _) = await app.LoginAsync("Owner", AdminPhone);
        var (owner, ownerId) = await app.LoginAsync("Builder");
        (await admin.PostAsJsonAsync($"/api/admin/users/{ownerId}/builder", new { approve = true }, Cancel)).EnsureSuccessStatusCode();
        (await owner.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel)).EnsureSuccessStatusCode();
        var secret = await TurnOnAsync(owner, "shop");
        var (browser, userId) = await app.LoginAsync();
        var tokens = await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret);

        switch (change)
        {
            case "consent_removed":
                Assert.Equal(HttpStatusCode.NoContent, (await browser.DeleteAsync("/api/account/allowed-sites/shop", Cancel)).StatusCode);
                break;
            case "client_off":
                Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync("/api/oauth/clients/shop", Cancel)).StatusCode);
                break;
            case "suspended":
                (await admin.PostAsJsonAsync($"/api/admin/users/{userId}/suspend", new { suspended = true }, Cancel)).EnsureSuccessStatusCode();
                break;
            default:
                await PostgresServer.ExecuteAsync(app.ConnectionString, $"DELETE FROM identity.users WHERE id = {userId}");
                break;
        }

        var info = await UserInfoAsync(app, tokens.GetProperty("access_token").GetString()!);
        var stored = await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT (SELECT count(*) FROM identity.oauth_tokens WHERE user_id = {userId}) + (SELECT count(*) FROM identity.oauth_refresh_tokens WHERE user_id = {userId})");
        if (change == "suspended")
        {
            // Lifting the suspension brings no token back.
            (await admin.PostAsJsonAsync($"/api/admin/users/{userId}/suspend", new { suspended = false }, Cancel)).EnsureSuccessStatusCode();
        }

        var refreshed = await RefreshAsync(app, tokens.GetProperty("refresh_token").GetString()!, secret);

        Assert.Equal(HttpStatusCode.Unauthorized, info.StatusCode);
        Assert.Equal(0, stored);
        // AUTH-66: a client that is off cannot prove itself any more: invalid_client; the rest is the grant: invalid_grant.
        Assert.Equal(change == "client_off" ? "invalid_client" : "invalid_grant", await ErrorCodeAsync(refreshed));
    }

    [Fact]
    [Trait("Rule", "AUTH-63")]
    [Trait("Rule", "AUTH-61")]
    public async Task AUTH63_a_tick_taken_back_stops_the_email_at_the_next_refresh()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var browser = await app.LoginByEmailAsync("sara@example.com");
        var query = Query(scope: "openid email offline_access");
        var tokens = await TokensAsync(app, await CodeAsync(browser, query, email: true), secret);

        await RedirectAsync(await AuthorizeAsync(browser, query + "&prompt=consent", "allow", email: false));
        var refreshed = await JsonAsync(await RefreshAsync(app, tokens.GetProperty("refresh_token").GetString()!, secret));

        Assert.Equal("sara@example.com", Claims(tokens.GetProperty("id_token").GetString()!).GetProperty("email").GetString());
        Assert.False(Claims(refreshed.GetProperty("id_token").GetString()!).TryGetProperty("email", out _));
    }

    [Fact]
    [Trait("Rule", "AUTH-62")]
    [Trait("Rule", "AUTH-63")]
    public async Task AUTH62_the_server_log_holds_no_token_code_or_secret()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var code = await CodeAsync(browser, Query(scope: OfflineScope));
        var tokens = await TokensAsync(app, code, secret);
        var refreshed = await JsonAsync(await RefreshAsync(app, tokens.GetProperty("refresh_token").GetString()!, secret));
        await RevokeAsync(app, refreshed.GetProperty("refresh_token").GetString()!, secret);

        var log = string.Join('\n', app.Logs.Lines.Select(line => line.Text));
        foreach (var value in new[] { code, secret, Verifier, tokens.GetProperty("access_token").GetString()!,
            tokens.GetProperty("refresh_token").GetString()!, refreshed.GetProperty("refresh_token").GetString()!,
            refreshed.GetProperty("access_token").GetString()! })
        {
            Assert.DoesNotContain(value, log, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("Rule", "AUTH-62")]
    public async Task AUTH62_migration_adds_the_refresh_tokens_with_nothing_new_on_and_rolls_back()
    {
        const string Before = "20261218130000_OAuthMethodPolicy";
        var database = await postgres.NewEmptyDatabaseAsync();
        var options = new DbContextOptionsBuilder<IdentityDb>()
            .UseNpgsql(database, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", IdentityDb.Schema))
            .UseSnakeCaseNamingConvention().ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)).Options;
        await using (var db = new IdentityDb(options))
        {
            await db.GetService<IMigrator>().MigrateAsync(Before, Cancel);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO identity.users (phone, display_name, created_at, builder) VALUES ('+989120000001', 'owner', now(), 2);
                INSERT INTO identity.oauth_clients (client_id, owner_user_id, secret_hash, created_at) VALUES ('shop', 1, '\x00', now());
                INSERT INTO identity.oauth_consents (user_id, client_id, owner_user_id, scopes, email, created_at)
                    VALUES (1, 'shop', 1, 'openid', false, now());
                INSERT INTO identity.oauth_tokens (token_hash, code_hash, client_id, user_id, scopes, email, expires_at)
                    VALUES ('\x01', '\x02', 'shop', 1, 'openid', false, now() + interval '1 hour');
                """, Cancel);
        }

        await using (var db = new IdentityDb(options)) await db.Database.MigrateAsync(Cancel);

        // Nothing new goes out for an existing client, consent or token.
        Assert.Equal("f f f", await PostgresServer.ScalarAsync<string>(database, """
            SELECT concat_ws(' ', (SELECT phone_allowed FROM identity.oauth_clients), (SELECT phone FROM identity.oauth_consents),
                (SELECT phone FROM identity.oauth_tokens))
            """));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database, "SELECT count(*) FROM identity.oauth_refresh_tokens"));
        await PostgresServer.ExecuteAsync(database, """
            INSERT INTO identity.oauth_refresh_tokens (token_hash, code_hash, client_id, user_id, scopes, email, phone, created_at, expires_at)
                VALUES ('\x03', '\x02', 'shop', 1, 'openid offline_access', false, false, now(), now() + interval '30 days');
            DELETE FROM identity.oauth_clients;
            DELETE FROM identity.users;
            """);
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database, "SELECT count(*) FROM identity.oauth_refresh_tokens"));

        await using (var db = new IdentityDb(options)) await db.GetService<IMigrator>().MigrateAsync(Before, Cancel);

        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM information_schema.tables WHERE table_name = 'oauth_refresh_tokens'"));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM information_schema.columns WHERE column_name = 'phone_allowed' OR (table_name LIKE 'oauth_%' AND column_name = 'phone')"));
    }

    // ---- AUTH-65 signing keys ----

    [Fact]
    [Trait("Rule", "AUTH-65")]
    public async Task AUTH65_key_rotation_keeps_sub_publishes_first_and_keeps_old_keys_for_a_while()
    {
        await using var app = await StartSitesAsync(postgres,
            ("Identity:OAuthKeyRotateDays", "10"), ("Identity:OAuthKeyPublishHours", "24"), ("Identity:OAuthKeyKeepDays", "7"));
        var (_, secret) = await ClientAsync(app);
        // The root EC key's rotation; the RSA keys (AUTH-73) rotate the same way beside it.
        await UseEs256Async(app);
        var browser = await app.LoginBySmsAsync("09121230065");
        var first = await TokensAsync(app, await CodeAsync(browser, Query(scope: OfflineScope)), secret);
        var firstId = first.GetProperty("id_token").GetString()!;
        var rootKid = new JsonWebToken(firstId).Kid;
        var refresh = first.GetProperty("refresh_token").GetString()!;

        async Task<(string IdToken, string Refresh)> RefreshNowAsync()
        {
            var body = await JsonAsync(await RefreshAsync(app, refresh, secret));
            return (body.GetProperty("id_token").GetString()!, body.GetProperty("refresh_token").GetString()!);
        }

        async Task<JsonWebKeySet> JwksAsync() => new(await NoJar(app).GetStringAsync("/oauth/jwks", Cancel));

        // Day 10: a new key is made and published, but the old one still signs.
        app.Time.Advance(TimeSpan.FromDays(10));
        var published = await JwksAsync();
        (var waitingId, refresh) = await RefreshNowAsync();

        // A day later the new key signs; the old one is still in the JWKS.
        app.Time.Advance(TimeSpan.FromHours(25));
        (var rotatedId, refresh) = await RefreshNowAsync();
        var both = await JwksAsync();
        var newKid = new JsonWebToken(rotatedId).Kid;

        // Seven days after the new key started, the old one leaves the JWKS and its private part is gone.
        app.Time.Advance(TimeSpan.FromDays(7));
        var raw = await NoJar(app).GetStringAsync("/oauth/jwks", Cancel);
        var later = new JsonWebKeySet(raw);

        Assert.Equal(2, EcKeys(published).Count);
        Assert.Equal(2, published.Keys.Count(k => k.Kty == "RSA"));
        Assert.Equal(rootKid, new JsonWebToken(waitingId).Kid);
        Assert.NotEqual(rootKid, newKid);
        Assert.Equal(2, EcKeys(both).Count);
        Assert.True((await CheckAsync(firstId, both.GetSigningKeys(), Issuer, "shop")).IsValid);
        Assert.True((await CheckAsync(rotatedId, both.GetSigningKeys(), Issuer, "shop")).IsValid);
        // The person's id on the site never changes with the key.
        Assert.Equal(Claims(firstId).GetProperty("sub").GetString(), Claims(rotatedId).GetProperty("sub").GetString());
        Assert.Equal([newKid], EcKeys(later).Select(k => k.Kid));
        Assert.Single(later.Keys, k => k.Kty == "RSA");
        Assert.False((await CheckAsync(firstId, later.GetSigningKeys(), Issuer, "shop")).IsValid);
        Assert.True((await CheckAsync(rotatedId, later.GetSigningKeys(), Issuer, "shop")).IsValid);
        // No private part in the JWKS, and the rotated key is sealed in the database (not a plain PKCS#8 key).
        Assert.DoesNotContain("\"d\"", raw, StringComparison.Ordinal);
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM identity.oauth_keys WHERE kid = '{rootKid}' AND private_key IS NULL"));
        var sealedKey = await PostgresServer.ScalarAsync<byte[]>(app.ConnectionString,
            $"SELECT private_key FROM identity.oauth_keys WHERE kid = '{newKid}'");
        using var probe = System.Security.Cryptography.ECDsa.Create();
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => probe.ImportPkcs8PrivateKey(sealedKey, out _));
    }

    [Fact]
    [Trait("Rule", "AUTH-65")]
    public async Task AUTH65_a_replaced_root_key_leaves_the_jwks_and_the_new_one_signs()
    {
        await using var app = await StartSitesAsync(postgres);
        var first = new JsonWebKeySet(await NoJar(app).GetStringAsync("/oauth/jwks", Cancel));
        // As if the admin had put another key in the key file: the old root's row stays from before.
        await PostgresServer.ExecuteAsync(app.ConnectionString, """
            UPDATE identity.oauth_keys SET kid = 'old-root', active_from = active_from - interval '1 day' WHERE private_key IS NULL
            """);
        app.Time.Advance(TimeSpan.FromMinutes(2));

        var keys = new JsonWebKeySet(await NoJar(app).GetStringAsync("/oauth/jwks", Cancel));

        Assert.Equal(EcKeys(first).Select(k => k.Kid), EcKeys(keys).Select(k => k.Kid));
        // AUTH-73: the RSA key was sealed with a key of the old root, so a new one is made.
        Assert.Single(keys.Keys, k => k.Kty == "RSA");
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_keys WHERE kid = 'old-root'"));
    }

    [Fact]
    [Trait("Rule", "AUTH-65")]
    public async Task AUTH65_no_rotation_when_turned_off()
    {
        await using var app = await StartSitesAsync(postgres, ("Identity:OAuthKeyRotateDays", "0"));
        app.Time.Advance(TimeSpan.FromDays(400));

        var keys = new JsonWebKeySet(await NoJar(app).GetStringAsync("/oauth/jwks", Cancel));

        Assert.Single(EcKeys(keys));
        Assert.Single(keys.Keys, k => k.Kty == "RSA");
    }

    // ---- helpers ----

    private const string OfflineScope = "openid offline_access";

    private static Task<TokenValidationResult> CheckAsync(string idToken, IEnumerable<SecurityKey> keys, string issuer, string audience) =>
        new JsonWebTokenHandler().ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKeys = keys,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256, SecurityAlgorithms.EcdsaSha256],
            // The test clock is not the machine's clock; exp and iat are checked as numbers.
            ValidateLifetime = false,
        });

    private static Task<HttpResponseMessage> SetAsync(HttpClient owner, string what, object body) =>
        owner.PutAsJsonAsync($"/api/oauth/clients/shop/{what}", body, Cancel);

    private static Task<HttpResponseMessage> SetPhoneAsync(HttpClient owner, bool allowed) =>
        owner.PutAsJsonAsync("/api/oauth/clients/shop/phone", new { phone_allowed = allowed }, Cancel);

    /// <summary>Allow on the consent screen with the phone ticked.</summary>
    private static async Task<HttpResponseMessage> PhoneAllowAsync(HttpClient browser, string query)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize")
        {
            Content = JsonContent.Create(new { query, answer = "allow", email = false, phone = true }),
        };
        request.Headers.Add("Origin", "https://localhost");
        return await browser.SendAsync(request, Cancel);
    }

    private static async Task<string[]> AuditAsync(DalanApp app, string action)
    {
        var rows = await PostgresServer.ScalarAsync<string>(app.ConnectionString,
            $"SELECT coalesce(string_agg(detail, ' ' ORDER BY id), '') FROM admin.audit_log WHERE action = '{action}'");
        return rows.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static HttpClient Server(DalanApp app, string client, string secret)
    {
        var server = DalanApp.From(NoJar(app), "80.1.2.3:44000");
        server.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Uri.EscapeDataString(client)}:{Uri.EscapeDataString(secret)}")));
        return server;
    }

    private static Task<HttpResponseMessage> RefreshAsync(
        DalanApp app, string refreshToken, string secret, string client = "shop", string? scope = null)
    {
        var form = new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken };
        if (scope is not null) form["scope"] = scope;
        return Server(app, client, secret).PostAsync("/oauth/token", new FormUrlEncodedContent(form), Cancel);
    }

    private static Task<HttpResponseMessage> RevokeAsync(
        DalanApp app, string token, string secret, string client = "shop", string? hint = null)
    {
        var form = new Dictionary<string, string> { ["token"] = token };
        if (hint is not null) form["token_type_hint"] = hint;
        return Server(app, client, secret).PostAsync("/oauth/revoke", new FormUrlEncodedContent(form), Cancel);
    }
}
