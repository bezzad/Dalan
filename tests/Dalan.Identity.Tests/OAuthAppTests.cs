using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Identity.Data;
using Dalan.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using static Dalan.Identity.Tests.Http;
using static Dalan.Identity.Tests.OAuth;

namespace Dalan.Identity.Tests;

/// <summary>
/// AUTH-56: Login with Dalan apps that are not Dalan sites: random id, exact return and logout addresses (loopback on any
/// port), confidential or public (PKCE always), allowed scopes, name, description and logo, deletion. AUTH-57: the same
/// account policy as a site client.
/// </summary>
public class OAuthAppTests(PostgresServer postgres)
{
    private const string Callback = "https://levelwise.example/auth/callback";
    private const string Bye = "https://levelwise.example/bye";

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_a_builder_registers_an_app_and_gets_its_secret_once()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, userId) = await OwnerAsync(app);

        var response = await CreateAsync(owner);
        var made = await JsonAsync(response);
        var clientId = made.GetProperty("client_id").GetString()!;
        var secret = made.GetProperty("secret").GetString()!;
        var list = await JsonAsync(await owner.GetAsync("/api/oauth/apps", Cancel));
        var one = await JsonAsync(await owner.GetAsync($"/api/oauth/apps/{clientId}", Cancel));
        var sites = await JsonAsync(await owner.GetAsync("/api/oauth/clients", Cancel));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Matches("^dln_[A-Za-z0-9_-]{22}$", clientId);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", secret);
        Assert.Equal("confidential", made.GetProperty("client_type").GetString());
        Assert.Equal("Levelwise", made.GetProperty("name").GetString());
        Assert.Equal("Practice plans", made.GetProperty("description").GetString());
        Assert.Equal([Callback], made.GetProperty("redirect_uris").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal([Bye], made.GetProperty("post_logout_redirect_uris").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(["openid", "profile", "email"], made.GetProperty("scopes").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("ANY_DALAN_ACCOUNT", made.GetProperty("account_policy").GetString());
        Assert.Equal("ANY_SUPPORTED_METHOD", made.GetProperty("method_policy").GetString());
        var listed = Assert.Single(list.GetProperty("apps").EnumerateArray());
        Assert.Equal(clientId, listed.GetProperty("client_id").GetString());
        Assert.DoesNotContain(secret, list.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(secret, one.ToString(), StringComparison.Ordinal);
        // The site list (CLI-190 part 1) stays the sites only.
        Assert.Empty(sites.GetProperty("clients").EnumerateArray());
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM identity.oauth_clients WHERE kind = 'app' AND secret_hash = sha256('{secret}'::bytea)"));
        Assert.Equal($"{userId} oauth.app.create app {clientId}", await PostgresServer.ScalarAsync<string>(app.ConnectionString,
            "SELECT user_id || ' ' || action || ' ' || target FROM admin.audit_log WHERE action = 'oauth.app.create'"));
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_only_an_approved_builder_registers_apps_and_only_the_owner_sees_them()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var clientId = await AppIdAsync(owner);
        var (other, _) = await app.LoginAsync("Other");

        var refused = await CreateAsync(other);
        var read = await other.GetAsync($"/api/oauth/apps/{clientId}", Cancel);
        var edit = await other.PutAsJsonAsync($"/api/oauth/apps/{clientId}", Body(), Cancel);
        var rules = await other.PutAsJsonAsync($"/api/oauth/clients/{clientId}/rules",
            new { account_policy = "VERIFIED_EMAIL", method_policy = "ANY_SUPPORTED_METHOD", max_auth_age = (int?)null, phone_allowed = false },
            Cancel);
        var delete = await other.DeleteAsync($"/api/oauth/apps/{clientId}", Cancel);
        var otherList = await JsonAsync(await other.GetAsync("/api/oauth/apps", Cancel));

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("not_builder", await ErrorCodeAsync(refused));
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, rules.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Empty(otherList.GetProperty("apps").EnumerateArray());
        Assert.Equal("ANY_DALAN_ACCOUNT", await PostgresServer.ScalarAsync<string>(app.ConnectionString,
            "SELECT account_policy FROM identity.oauth_clients WHERE kind = 'app'"));
    }

    [Theory]
    [Trait("Rule", "AUTH-56")]
    [InlineData("http://levelwise.example/cb")]
    [InlineData("https://levelwise.example/cb#part")]
    [InlineData("https://user@levelwise.example/cb")]
    [InlineData("https://levelwise.example/c b")]
    [InlineData("//levelwise.example/cb")]
    [InlineData("/cb")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://127.0.0.2/cb")]
    [InlineData("http://localhost.evil.com/cb")]
    [InlineData("https://levelwise.example\\@evil.com/cb")]
    [InlineData("")]
    public async Task AUTH56_a_wrong_return_address_saves_nothing(string address)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);

        var response = await CreateAsync(owner, Body(redirects: [address]));
        var logout = await CreateAsync(owner, Body(logouts: [address]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_redirect_uri", await ErrorCodeAsync(response));
        Assert.Equal(HttpStatusCode.BadRequest, logout.StatusCode);
        Assert.Equal("invalid_post_logout_redirect_uri", await ErrorCodeAsync(logout));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_clients"));
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_names_types_scopes_and_counts_are_checked()
    {
        await using var app = await StartSitesAsync(postgres, ("Identity:OAuthAppsPerOwner", "1"), ("Identity:OAuthAppAddresses", "2"));
        var (owner, _) = await OwnerAsync(app);

        var noName = await CreateAsync(owner, Body(name: " "));
        var longName = await CreateAsync(owner, Body(name: new string('a', 61)));
        var badType = await CreateAsync(owner, Body(type: "hybrid"));
        var badScope = await CreateAsync(owner, Body(scopes: ["openid", "admin"]));
        var noRedirect = await CreateAsync(owner, Body(redirects: []));
        var tooMany = await CreateAsync(owner, Body(redirects: [Callback, Callback + "2", Callback + "3"]));
        var first = await CreateAsync(owner, Body(scopes: ["profile"]));
        var second = await CreateAsync(owner);

        Assert.Equal("invalid_name", await ErrorCodeAsync(noName));
        Assert.Equal("invalid_name", await ErrorCodeAsync(longName));
        Assert.Equal("invalid_client_type", await ErrorCodeAsync(badType));
        Assert.Equal("invalid_scope", await ErrorCodeAsync(badScope));
        Assert.Equal("invalid_redirect_uri", await ErrorCodeAsync(noRedirect));
        Assert.Equal("too_many_addresses", await ErrorCodeAsync(tooMany));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        // openid is always allowed: an app without it could not log anyone in.
        Assert.Equal(["openid", "profile"], (await JsonAsync(first)).GetProperty("scopes").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("too_many_apps", await ErrorCodeAsync(second));
    }

    [Theory]
    [Trait("Rule", "AUTH-56")]
    [InlineData("https://levelwise.example/auth/callback?x=1")]
    [InlineData("https://levelwise.example/auth/")]
    [InlineData("https://levelwise.example/auth/callback/")]
    [InlineData("https://LEVELWISE.example/auth/callback")]
    [InlineData("https://levelwise.example:443/auth/callback")]
    [InlineData("https://levelwise.example/auth/callback#x")]
    [InlineData("http://levelwise.example/auth/callback")]
    public async Task AUTH56_only_the_exact_return_address_is_followed(string redirect)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var clientId = await AppIdAsync(owner);
        var (browser, _) = await app.LoginAsync();

        var response = await AuthorizeAsync(browser, Query(clientId, redirect));
        var body = await JsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_redirect_uri", body.GetProperty("error").GetString());
        Assert.False(body.TryGetProperty("redirect", out _));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_codes"));
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_a_confidential_app_logs_a_person_in_with_its_secret()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var made = await JsonAsync(await CreateAsync(owner));
        var clientId = made.GetProperty("client_id").GetString()!;
        var secret = made.GetProperty("secret").GetString()!;
        var (browser, _) = await app.LoginAsync();

        var consent = await JsonAsync(await AuthorizeAsync(browser, Query(clientId, Callback)));
        var back = await RedirectAsync(await AuthorizeAsync(browser, Query(clientId, Callback), "allow"));
        var code = Params(back)["code"];
        var noSecret = await AppTokenAsync(app, clientId, code, null);
        var tokens = await JsonAsync(await AppTokenAsync(app, clientId, await CodeAsync(browser, Query(clientId, Callback)), secret));
        var info = await JsonAsync(await UserInfoAsync(app, tokens.GetProperty("access_token").GetString()!));

        Assert.Equal("Levelwise", consent.GetProperty("consent").GetProperty("app_name").GetString());
        Assert.Equal("https://levelwise.example", consent.GetProperty("consent").GetProperty("url").GetString());
        Assert.StartsWith(Callback + "?code=", back.ToString(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, noSecret.StatusCode);
        Assert.Equal("invalid_client", await ErrorCodeAsync(noSecret));
        Assert.Equal(clientId, Claims(tokens.GetProperty("id_token").GetString()!).GetProperty("aud").GetString());
        Assert.Equal(Claims(tokens.GetProperty("id_token").GetString()!).GetProperty("sub").GetString(), info.GetProperty("sub").GetString());
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_a_public_app_swaps_its_code_without_a_secret()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var made = await JsonAsync(await CreateAsync(owner, Body(type: "public")));
        var clientId = made.GetProperty("client_id").GetString()!;
        var (browser, _) = await app.LoginAsync();

        var wrong = await AppTokenAsync(app, clientId, await CodeAsync(browser, Query(clientId, Callback)), null, NewVerifier());
        var withSecret = await AppTokenAsync(app, clientId, await CodeAsync(browser, Query(clientId, Callback)), "anything");
        var ok = await AppTokenAsync(app, clientId, await CodeAsync(browser, Query(clientId, Callback)), null);
        var newSecret = await owner.PostAsync($"/api/oauth/apps/{clientId}/secret", null, Cancel);
        var discovery = await NoJar(app).GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", Cancel);

        Assert.False(made.TryGetProperty("secret", out _));
        Assert.Equal("public", made.GetProperty("client_type").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(wrong));
        Assert.Equal(HttpStatusCode.Unauthorized, withSecret.StatusCode);
        Assert.Equal("invalid_client", await ErrorCodeAsync(withSecret));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.True((await JsonAsync(ok)).TryGetProperty("id_token", out _));
        Assert.Equal(HttpStatusCode.BadRequest, newSecret.StatusCode);
        Assert.Equal("public_client", await ErrorCodeAsync(newSecret));
        Assert.Contains("none", discovery.GetProperty("token_endpoint_auth_methods_supported").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_a_loopback_address_takes_any_port()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var clientId = await AppIdAsync(owner, Body(type: "public", redirects: ["http://127.0.0.1/callback", "http://[::1]/callback"]));
        var (browser, _) = await app.LoginAsync();

        var port = await AuthorizeAsync(browser, Query(clientId, "http://127.0.0.1:53121/callback"));
        var v6 = await AuthorizeAsync(browser, Query(clientId, "http://[::1]:8080/callback"));
        var plain = await AuthorizeAsync(browser, Query(clientId, "http://127.0.0.1/callback"));
        var otherPath = await AuthorizeAsync(browser, Query(clientId, "http://127.0.0.1:53121/other"));
        var foreign = await AuthorizeAsync(browser, Query(clientId, "http://example.com/callback"));
        var badPort = await AuthorizeAsync(browser, Query(clientId, "http://127.0.0.1:99999/callback"));
        var code = await CodeAsync(browser, Query(clientId, "http://127.0.0.1:53121/callback"));
        var tokens = await AppTokenAsync(app, clientId, code, null, redirect: "http://127.0.0.1:53121/callback");

        Assert.True((await JsonAsync(port)).TryGetProperty("consent", out _));
        Assert.True((await JsonAsync(v6)).TryGetProperty("consent", out _));
        Assert.True((await JsonAsync(plain)).TryGetProperty("consent", out _));
        Assert.Equal("invalid_redirect_uri", await ErrorCodeAsync(otherPath));
        Assert.Equal("invalid_redirect_uri", await ErrorCodeAsync(foreign));
        Assert.Equal("invalid_redirect_uri", await ErrorCodeAsync(badPort));
        Assert.Equal(HttpStatusCode.OK, tokens.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_only_the_allowed_scopes_are_given()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var made = await JsonAsync(await CreateAsync(owner, Body(scopes: ["openid", "profile"])));
        var clientId = made.GetProperty("client_id").GetString()!;
        var (browser, _) = await app.LoginAsync();

        var consent = await JsonAsync(await AuthorizeAsync(browser, Query(clientId, Callback, "openid email profile offline_access")));
        var code = await CodeAsync(browser, Query(clientId, Callback, "openid email profile offline_access"));
        var tokens = await JsonAsync(await AppTokenAsync(app, clientId, code, made.GetProperty("secret").GetString()));

        Assert.Equal(["openid", "profile"], consent.GetProperty("consent").GetProperty("scopes").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("openid profile", tokens.GetProperty("scope").GetString());
        Assert.False(tokens.TryGetProperty("refresh_token", out _));
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_the_owner_edits_an_app_but_never_its_type()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, userId) = await OwnerAsync(app);
        var clientId = await AppIdAsync(owner);

        var edited = await owner.PutAsJsonAsync($"/api/oauth/apps/{clientId}",
            Body(name: "Levelwise 2", description: "", redirects: ["https://levelwise.example/new"], logouts: [], scopes: ["openid"]), Cancel);
        var typeChange = await owner.PutAsJsonAsync($"/api/oauth/apps/{clientId}", Body(type: "public"), Cancel);
        var body = await JsonAsync(edited);
        var (browser, _) = await app.LoginAsync();
        var oldAddress = await AuthorizeAsync(browser, Query(clientId, Callback));
        var newAddress = await AuthorizeAsync(browser, Query(clientId, "https://levelwise.example/new"));

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal("Levelwise 2", body.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("description").ValueKind);
        Assert.Empty(body.GetProperty("post_logout_redirect_uris").EnumerateArray());
        Assert.Equal("confidential", body.GetProperty("client_type").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, typeChange.StatusCode);
        Assert.Equal("client_type_fixed", await ErrorCodeAsync(typeChange));
        Assert.Equal("invalid_redirect_uri", await ErrorCodeAsync(oldAddress));
        Assert.True((await JsonAsync(newAddress)).TryGetProperty("consent", out _));
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM admin.audit_log WHERE action = 'oauth.app.edit' AND user_id = {userId}"));
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_a_new_secret_replaces_the_old_one()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var made = await JsonAsync(await CreateAsync(owner));
        var clientId = made.GetProperty("client_id").GetString()!;
        var old = made.GetProperty("secret").GetString()!;
        var (browser, _) = await app.LoginAsync();

        var response = await owner.PostAsync($"/api/oauth/apps/{clientId}/secret", null, Cancel);
        var secret = (await JsonAsync(response)).GetProperty("secret").GetString()!;
        var withOld = await AppTokenAsync(app, clientId, await CodeAsync(browser, Query(clientId, Callback)), old);
        var withNew = await AppTokenAsync(app, clientId, await CodeAsync(browser, Query(clientId, Callback)), secret);

        Assert.NotEqual(old, secret);
        Assert.Equal(HttpStatusCode.Unauthorized, withOld.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withNew.StatusCode);
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM admin.audit_log WHERE action = 'oauth.secret' AND target = 'app {clientId}'"));
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_deleting_an_app_ends_its_tokens_and_consents()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var made = await JsonAsync(await CreateAsync(owner, Body(scopes: ["openid", "offline_access"])));
        var clientId = made.GetProperty("client_id").GetString()!;
        var secret = made.GetProperty("secret").GetString()!;
        var (browser, _) = await app.LoginAsync();
        var tokens = await JsonAsync(await AppTokenAsync(app, clientId, await CodeAsync(browser, Query(clientId, Callback, "openid offline_access")), secret));
        var pending = await CodeAsync(browser, Query(clientId, Callback));

        var deleted = await owner.DeleteAsync($"/api/oauth/apps/{clientId}", Cancel);
        var info = await UserInfoAsync(app, tokens.GetProperty("access_token").GetString()!);
        var code = await AppTokenAsync(app, clientId, pending, secret);
        var login = await AuthorizeAsync(browser, Query(clientId, Callback));
        var allowed = await JsonAsync(await browser.GetAsync("/api/account/allowed-sites", Cancel));

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, info.StatusCode);
        // AUTH-66: a deleted app is an unknown client.
        Assert.Equal(HttpStatusCode.Unauthorized, code.StatusCode);
        Assert.Equal("invalid_client", await ErrorCodeAsync(login));
        Assert.Empty(allowed.GetProperty("sites").EnumerateArray());
        foreach (var table in new[] { "oauth_clients", "oauth_consents", "oauth_codes", "oauth_tokens", "oauth_refresh_tokens" })
        {
            Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
                $"SELECT count(*) FROM identity.{table} WHERE client_id = '{clientId}'"));
        }

        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM admin.audit_log WHERE action = 'oauth.app.delete' AND target = 'app {clientId}'"));
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_the_allowed_list_names_the_app()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var clientId = await AppIdAsync(owner);
        var (browser, _) = await app.LoginAsync();
        await CodeAsync(browser, Query(clientId, Callback));

        var allowed = Assert.Single((await JsonAsync(await browser.GetAsync("/api/account/allowed-sites", Cancel)))
            .GetProperty("sites").EnumerateArray());

        Assert.Equal(clientId, allowed.GetProperty("client_id").GetString());
        Assert.Equal("Levelwise", allowed.GetProperty("name").GetString());
        Assert.Equal("https://levelwise.example", allowed.GetProperty("url").GetString());
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_logout_returns_only_to_a_registered_logout_address()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var made = await JsonAsync(await CreateAsync(owner));
        var clientId = made.GetProperty("client_id").GetString()!;
        var browser = await app.LoginBySmsAsync("09121230056");
        var idToken = (await JsonAsync(await AppTokenAsync(app, clientId, await CodeAsync(browser, Query(clientId, Callback)),
            made.GetProperty("secret").GetString()))).GetProperty("id_token").GetString()!;

        var callback = await LogoutAsync(browser, LogoutQuery(idToken, Callback), "no");
        var prefix = await LogoutAsync(browser, LogoutQuery(idToken, Bye + "/more"), "no");
        var question = await JsonAsync(await LogoutAsync(browser, LogoutQuery(idToken, Bye), null));
        var back = await RedirectAsync(await LogoutAsync(browser, LogoutQuery(idToken, Bye), "yes"));

        Assert.Equal("invalid_post_logout_redirect_uri", await ErrorCodeAsync(callback));
        Assert.Equal("invalid_post_logout_redirect_uri", await ErrorCodeAsync(prefix));
        Assert.Equal(clientId, question.GetProperty("logout").GetProperty("client_id").GetString());
        Assert.Equal($"{Bye}?state=s-56", back.ToString());
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_a_logo_is_a_small_picture_served_by_dalan()
    {
        await using var app = await StartSitesAsync(postgres, ("Identity:OAuthAppLogoKb", "1"));
        var (owner, _) = await OwnerAsync(app);
        var clientId = await AppIdAsync(owner);
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[100]];

        var svg = await PutLogoAsync(owner, clientId, "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray());
        var big = await PutLogoAsync(owner, clientId, [.. png, .. new byte[2000]]);
        var ok = await PutLogoAsync(owner, clientId, png);
        var logoUrl = (await JsonAsync(ok)).GetProperty("logo").GetString()!;
        var served = await NoJar(app).GetAsync(logoUrl, Cancel);
        var (browser, _) = await app.LoginAsync();
        var consent = await JsonAsync(await AuthorizeAsync(browser, Query(clientId, Callback)));
        var removed = await owner.DeleteAsync($"/api/oauth/apps/{clientId}/logo", Cancel);
        var gone = await NoJar(app).GetAsync(logoUrl, Cancel);

        Assert.Equal("invalid_logo", await ErrorCodeAsync(svg));
        Assert.Equal("logo_too_big", await ErrorCodeAsync(big));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal("image/png", served.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", served.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(png, await served.Content.ReadAsByteArrayAsync(Cancel));
        Assert.Equal(logoUrl, consent.GetProperty("consent").GetProperty("app_logo").GetString());
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-57")]
    public async Task AUTH57_an_app_keeps_its_account_policy_on_the_server()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var made = await JsonAsync(await CreateAsync(owner));
        var clientId = made.GetProperty("client_id").GetString()!;
        var (browser, _) = await app.LoginAsync();
        var code = await CodeAsync(browser, Query(clientId, Callback));

        var saved = await owner.PutAsJsonAsync($"/api/oauth/clients/{clientId}/rules",
            new { account_policy = "VERIFIED_EMAIL", method_policy = "ANY_SUPPORTED_METHOD", max_auth_age = (int?)null, phone_allowed = false },
            Cancel);
        var login = await AuthorizeAsync(browser, Query(clientId, Callback) + "&acr_values=x&claims=%7B%7D");
        var token = await AppTokenAsync(app, clientId, code, made.GetProperty("secret").GetString());

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("VERIFIED_EMAIL", (await JsonAsync(saved)).GetProperty("account_policy").GetString());
        var step = (await JsonAsync(login)).GetProperty("step");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal("account", step.GetProperty("reason").GetString());
        Assert.Equal("https://levelwise.example", step.GetProperty("url").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, token.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(token));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM identity.oauth_tokens WHERE client_id = '{clientId}'"));
    }

    [Fact]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH56_migration_keeps_site_clients_as_they_are_and_rolls_back()
    {
        const string Before = "20261218150000_OAuthKeys";
        var database = await postgres.NewEmptyDatabaseAsync();
        var options = new DbContextOptionsBuilder<IdentityDb>()
            .UseNpgsql(database, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", IdentityDb.Schema))
            .UseSnakeCaseNamingConvention().ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)).Options;
        await using (var db = new IdentityDb(options))
        {
            await db.GetService<IMigrator>().MigrateAsync(Before, Cancel);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO identity.users (phone, display_name, created_at, builder) VALUES ('+989120000001', 'owner', now(), 2);
                INSERT INTO identity.oauth_clients (client_id, owner_user_id, secret_hash, created_at, account_policy)
                    VALUES ('shop', 1, '\x00', now(), 'VERIFIED_EMAIL');
                """, Cancel);
        }

        await using (var db = new IdentityDb(options)) await db.Database.MigrateAsync(Cancel);

        Assert.Equal("site confidential VERIFIED_EMAIL 0 0 true", await PostgresServer.ScalarAsync<string>(database, """
            SELECT kind || ' ' || client_type || ' ' || account_policy || ' ' || cardinality(redirect_uris) || ' '
                || cardinality(post_logout_redirect_uris) || ' ' || (allowed_scopes IS NULL) FROM identity.oauth_clients
            """));
        var bad = await Assert.ThrowsAsync<PostgresException>(() => PostgresServer.ExecuteAsync(database,
            "UPDATE identity.oauth_clients SET client_type = 'hybrid'"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, bad.SqlState);
        await Assert.ThrowsAsync<PostgresException>(() => PostgresServer.ExecuteAsync(database,
            "UPDATE identity.oauth_clients SET kind = 'other'"));

        await using (var db = new IdentityDb(options)) await db.GetService<IMigrator>().MigrateAsync(Before, Cancel);

        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM information_schema.columns WHERE table_name = 'oauth_clients' AND column_name IN ('kind', 'logo')"));
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(database, "SELECT count(*) FROM identity.oauth_clients"));
    }

    private static object Body(
        string name = "Levelwise", string? description = "Practice plans", string? type = "confidential", string[]? redirects = null,
        string[]? logouts = null, string[]? scopes = null) => new
        {
            name,
            description,
            client_type = type,
            redirect_uris = redirects ?? [Callback],
            post_logout_redirect_uris = logouts ?? [Bye],
            scopes = scopes ?? ["openid", "profile", "email"],
        };

    private static Task<HttpResponseMessage> CreateAsync(HttpClient owner, object? body = null) =>
        owner.PostAsJsonAsync("/api/oauth/apps", body ?? Body(), Cancel);

    private static async Task<string> AppIdAsync(HttpClient owner, object? body = null)
    {
        var response = await CreateAsync(owner, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await JsonAsync(response)).GetProperty("client_id").GetString()!;
    }

    /// <summary>The app's server (or a public app) swaps a code: the secret in the form, or none.</summary>
    private static Task<HttpResponseMessage> AppTokenAsync(
        DalanApp app, string clientId, string code, string? secret, string? verifier = null, string redirect = Callback)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirect,
            ["code_verifier"] = verifier ?? Verifier,
            ["client_id"] = clientId,
        };
        if (secret is not null) form["client_secret"] = secret;
        return DalanApp.From(NoJar(app), "80.1.2.3:44000").PostAsync("/oauth/token", new FormUrlEncodedContent(form), Cancel);
    }

    private static async Task<HttpResponseMessage> PutLogoAsync(HttpClient owner, string clientId, byte[] bytes)
    {
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return await owner.PutAsync($"/api/oauth/apps/{clientId}/logo", content, Cancel);
    }

    private static string LogoutQuery(string idToken, string back) =>
        $"id_token_hint={Uri.EscapeDataString(idToken)}&post_logout_redirect_uri={Uri.EscapeDataString(back)}&state=s-56";

    private static async Task<HttpResponseMessage> LogoutAsync(HttpClient browser, string query, string? answer)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/logout") { Content = JsonContent.Create(new { query, answer }) };
        request.Headers.Add("Origin", "https://localhost");
        return await browser.SendAsync(request, Cancel);
    }
}
