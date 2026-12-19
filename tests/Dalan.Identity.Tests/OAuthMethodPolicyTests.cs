using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Identity.Data;
using Dalan.Identity.OAuth;
using Dalan.Identity.Sessions;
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
/// AUTH-58 (method policy), AUTH-59 (prompt, max_age, acr_values), AUTH-60 (missing steps A to D), AUTH-67 (impossible
/// settings), AUTH-68 (auth_time, acr, amr from the session's proof log), AUTH-69 (cancel E, prompt=none F, loop guard).
/// </summary>
public class OAuthMethodPolicyTests(PostgresServer postgres)
{
    private const string Password = "correct horse";

    // ---- the pure rules ----

    [Fact]
    [Trait("Rule", "AUTH-58")]
    public void AUTH58_names_and_truth_table()
    {
        Assert.Equal(["ANY_SUPPORTED_METHOD", "EMAIL_AUTHENTICATION", "PHONE_AUTHENTICATION", "EMAIL_OR_PHONE_AUTHENTICATION",
            "BOTH_EMAIL_AND_PHONE_AUTHENTICATION"], MethodPolicies.AllNames.ToList());
        foreach (var policy in Enum.GetValues<MethodPolicy>()) Assert.Equal(policy, MethodPolicies.Parse(MethodPolicies.Name(policy)));
        Assert.Null(MethodPolicies.Parse("phone_authentication"));
        Assert.Null(MethodPolicies.Parse(null));
        Assert.Equal(MethodPolicy.AnySupportedMethod, MethodPolicies.Default);

        bool[] both = [false, true];
        var pairs = (from e in both from p in both select (e, p)).ToList();
        int Met(MethodPolicy policy) => pairs.Count(pair => MethodPolicies.IsMet(policy, pair.e, pair.p));
        Assert.Equal([4, 2, 2, 3, 1], Enum.GetValues<MethodPolicy>().Select(Met).ToList());
    }

    [Fact]
    [Trait("Rule", "AUTH-59")]
    public void AUTH59_a_request_only_makes_the_method_policy_stronger()
    {
        foreach (var a in Enum.GetValues<MethodPolicy>())
        foreach (var b in Enum.GetValues<MethodPolicy>())
        {
            var made = MethodPolicies.Stronger(a, b);
            Assert.True(MethodPolicies.Covers(made, a), $"{a}+{b}");
            Assert.True(MethodPolicies.Covers(made, b), $"{a}+{b}");
            Assert.Equal(made, MethodPolicies.Stronger(b, a));
        }

        Assert.Equal(MethodPolicy.BothEmailAndPhoneAuthentication,
            MethodPolicies.Stronger(MethodPolicy.EmailAuthentication, MethodPolicy.PhoneAuthentication));
        Assert.Equal(MethodPolicy.PhoneAuthentication,
            MethodPolicies.Stronger(MethodPolicy.PhoneAuthentication, MethodPolicy.AnySupportedMethod));
        Assert.Equal(MethodPolicy.EmailAuthentication,
            MethodPolicies.Stronger(MethodPolicy.EmailOrPhoneAuthentication, MethodPolicy.EmailAuthentication));
        Assert.Equal("https://dalanet.ir/acr/both-email-and-phone-authentication",
            MethodPolicies.Acr(Issuer, MethodPolicy.BothEmailAndPhoneAuthentication));
        Assert.Equal(MethodPolicy.PhoneAuthentication, MethodPolicies.FromAcr(Issuer, "https://dalanet.ir/acr/phone-authentication"));
        Assert.Null(MethodPolicies.FromAcr(Issuer, "https://evil.example/acr/phone-authentication"));
    }

    [Fact]
    [Trait("Rule", "AUTH-67")]
    public void AUTH67_a_policy_needs_what_the_server_can_send()
    {
        Assert.True(MethodPolicies.IsPossible(MethodPolicy.AnySupportedMethod, smsOn: false, emailOn: false));
        Assert.False(MethodPolicies.IsPossible(MethodPolicy.PhoneAuthentication, smsOn: false, emailOn: true));
        Assert.False(MethodPolicies.IsPossible(MethodPolicy.EmailAuthentication, smsOn: true, emailOn: false));
        Assert.True(MethodPolicies.IsPossible(MethodPolicy.EmailOrPhoneAuthentication, smsOn: false, emailOn: true));
        Assert.False(MethodPolicies.IsPossible(MethodPolicy.EmailOrPhoneAuthentication, smsOn: false, emailOn: false));
        Assert.False(MethodPolicies.IsPossible(MethodPolicy.BothEmailAndPhoneAuthentication, smsOn: true, emailOn: false));
        Assert.True(MethodPolicies.IsPossible(MethodPolicy.BothEmailAndPhoneAuthentication, smsOn: true, emailOn: true));
    }

    [Theory]
    [Trait("Rule", "AUTH-68")]
    [InlineData("sms totp", "sms otp totp mfa")]
    [InlineData("pwd", "pwd")]
    [InlineData("pwd totp", "pwd otp totp mfa")]
    [InlineData("pwd otp", "pwd otp mfa")]
    [InlineData("email sms", "sms email")]
    [InlineData("pwd sms", "pwd sms mfa")]
    [InlineData("github", "github")]
    [InlineData("google email", "email google")]
    [InlineData("dev", "")]
    public void AUTH68_amr_comes_only_from_real_proofs(string proven, string amr)
    {
        var at = DateTimeOffset.UnixEpoch;
        var proofs = proven.Split(' ').Select((method, i) => new SessionProof(method, at.AddSeconds(i))).ToList();

        Assert.Equal(amr.Split(' ', StringSplitOptions.RemoveEmptyEntries), AuthenticationMethods.Amr(proofs));
        Assert.Equal(at.AddSeconds(proofs.Count - 1), AuthenticationMethods.AuthTime(proofs));
        Assert.Null(AuthenticationMethods.AuthTime([]));
    }

    // ---- AUTH-58, AUTH-67: the owner's save ----

    [Fact]
    [Trait("Rule", "AUTH-58")]
    public async Task AUTH58_a_new_client_is_any_method_and_the_owner_changes_it()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, userId) = await OwnerAsync(app, "shop");
        var made = await JsonAsync(await owner.PostAsJsonAsync("/api/oauth/clients", new { site = "shop" }, Cancel));
        var (other, _) = await app.LoginAsync("Other");

        var set = await SetMethodAsync(owner, "BOTH_EMAIL_AND_PHONE_AUTHENTICATION", 120);
        var notYours = await SetMethodAsync(other, "ANY_SUPPORTED_METHOD");
        var listed = (await JsonAsync(await owner.GetAsync("/api/oauth/clients", Cancel))).GetProperty("clients")[0];

        Assert.Equal("ANY_SUPPORTED_METHOD", made.GetProperty("method_policy").GetString());
        Assert.Equal(JsonValueKind.Null, made.GetProperty("max_auth_age").ValueKind);
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, notYours.StatusCode);
        Assert.Equal("BOTH_EMAIL_AND_PHONE_AUTHENTICATION", listed.GetProperty("method_policy").GetString());
        Assert.Equal(120, listed.GetProperty("max_auth_age").GetInt32());
        Assert.Equal($"{userId} site shop BOTH_EMAIL_AND_PHONE_AUTHENTICATION 120", await PostgresServer.ScalarAsync<string>(
            app.ConnectionString, "SELECT user_id || ' ' || target || ' ' || detail FROM admin.audit_log WHERE action = 'oauth.method_policy'"));
    }

    [Theory]
    [Trait("Rule", "AUTH-67")]
    [InlineData("PHONE_AUTHENTICATION", false, true, "method_unavailable")]
    [InlineData("BOTH_EMAIL_AND_PHONE_AUTHENTICATION", false, true, "method_unavailable")]
    [InlineData("EMAIL_AUTHENTICATION", true, false, "method_unavailable")]
    [InlineData("EMAIL_OR_PHONE_AUTHENTICATION", false, false, "method_unavailable")]
    [InlineData("VERIFIED_ANYTHING", true, true, "invalid_method_policy")]
    [InlineData("phone_authentication", true, true, "invalid_method_policy")]
    [InlineData(null, true, true, "invalid_method_policy")]
    public async Task AUTH67_an_impossible_or_unknown_method_policy_is_refused(string? policy, bool smsOn, bool emailOn, string error)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        app.Sms.IsOn = smsOn;
        app.Email.IsOn = emailOn;

        var response = await SetMethodAsync(owner, policy);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(error, await ErrorCodeAsync(response));
        Assert.Equal("ANY_SUPPORTED_METHOD", await MethodAsync(app));
    }

    [Fact]
    [Trait("Rule", "AUTH-67")]
    public async Task AUTH67_the_client_list_says_which_methods_the_server_can_do()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        app.Sms.IsOn = false;
        app.Email.IsOn = true;

        var list = await JsonAsync(await owner.GetAsync("/api/oauth/clients", Cancel));

        Assert.False(list.GetProperty("methods").GetProperty("sms").GetBoolean());
        Assert.True(list.GetProperty("methods").GetProperty("email").GetBoolean());
        Assert.True(list.GetProperty("fresh_proof_seconds").GetInt32() > 0);
        Assert.Equal(1, list.GetProperty("clients").GetArrayLength());
        Assert.Equal("https://shop.sites.test", list.GetProperty("clients")[0].GetProperty("return_origins")[0].GetString());
        Assert.Equal(["openid", "profile", "email", "phone", "offline_access"],
            list.GetProperty("scopes").EnumerateArray().Select(scope => scope.GetString()!).ToList());
    }

    [Fact]
    [Trait("Rule", "AUTH-67")]
    public async Task AUTH67_the_dashboard_saves_all_rules_or_none_only_for_the_owner()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        var (other, _) = await app.LoginAsync("Other");
        const string path = "/api/oauth/clients/shop/rules";
        var draft = new
        {
            account_policy = "VERIFIED_EMAIL_AND_PHONE", method_policy = "PHONE_AUTHENTICATION",
            max_auth_age = 75, phone_allowed = true,
        };
        async Task<JsonElement> ReadAsync() =>
            (await JsonAsync(await owner.GetAsync("/api/oauth/clients", Cancel))).GetProperty("clients")[0];

        app.Sms.IsOn = true;
        var before = await ReadAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(path, draft, Cancel)).StatusCode);
        Assert.Equal("invalid_account_policy", await ErrorCodeAsync(await owner.PutAsJsonAsync(path, draft with { account_policy = "UNKNOWN" }, Cancel)));
        Assert.Equal("invalid_method_policy", await ErrorCodeAsync(await owner.PutAsJsonAsync(path, draft with { method_policy = "UNKNOWN" }, Cancel)));
        Assert.Equal("invalid_max_auth_age", await ErrorCodeAsync(await owner.PutAsJsonAsync(path, draft with { max_auth_age = 0 }, Cancel)));
        Assert.Equal("bad_request", await ErrorCodeAsync(await owner.PutAsJsonAsync(path,
            new { draft.account_policy, draft.method_policy, draft.phone_allowed }, Cancel)));
        app.Sms.IsOn = false;
        Assert.Equal("method_unavailable", await ErrorCodeAsync(await owner.PutAsJsonAsync(path, draft, Cancel)));
        Assert.Equal(before.GetRawText(), (await ReadAsync()).GetRawText());

        app.Sms.IsOn = true;
        (await owner.PutAsJsonAsync(path, draft, Cancel)).EnsureSuccessStatusCode();
        var saved = await ReadAsync();
        Assert.Equal(draft.account_policy, saved.GetProperty("account_policy").GetString());
        Assert.Equal(draft.method_policy, saved.GetProperty("method_policy").GetString());
        Assert.Equal(75, saved.GetProperty("max_auth_age").GetInt32());
        Assert.True(saved.GetProperty("phone_allowed").GetBoolean());
        Assert.False(saved.TryGetProperty("secret", out _));
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            "SELECT count(*) FROM admin.audit_log WHERE action = 'oauth.rules' AND target = 'site shop'"));
        var defaults = new { draft.account_policy, draft.method_policy, max_auth_age = (int?)null, phone_allowed = false };
        (await owner.PutAsJsonAsync(path, defaults, Cancel)).EnsureSuccessStatusCode();
        var reset = await ReadAsync();
        Assert.Equal(JsonValueKind.Null, reset.GetProperty("max_auth_age").ValueKind);
        Assert.False(reset.GetProperty("phone_allowed").GetBoolean());
    }

    [Theory]
    [Trait("Rule", "AUTH-58")]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task AUTH58_a_wrong_max_auth_age_is_refused(int age)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);

        var response = await SetMethodAsync(owner, "PHONE_AUTHENTICATION", age);

        Assert.Equal("invalid_max_auth_age", await ErrorCodeAsync(response));
        Assert.Equal("ANY_SUPPORTED_METHOD", await MethodAsync(app));
    }

    [Fact]
    [Trait("Rule", "AUTH-67")]
    public async Task AUTH67_a_policy_that_became_impossible_is_temporarily_unavailable()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        (await SetMethodAsync(owner, "PHONE_AUTHENTICATION")).EnsureSuccessStatusCode();
        var (browser, _) = await app.LoginAsync();
        app.Sms.IsOn = false;

        var back = Params(await RedirectAsync(await AuthorizeAsync(browser, Query())));

        Assert.Equal("temporarily_unavailable", back["error"]);
        Assert.Equal("st-1", back["state"]);
        Assert.Equal(0, await CodesAsync(app));
    }

    // ---- AUTH-58, AUTH-60 D: step-up inside the same session ----

    [Fact]
    [Trait("Rule", "AUTH-58")]
    [Trait("Rule", "AUTH-60")]
    [Trait("Rule", "AUTH-68")]
    public async Task AUTH60_D_an_email_session_proves_the_phone_by_sms_in_the_same_session()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        (await SetMethodAsync(owner, "PHONE_AUTHENTICATION")).EnsureSuccessStatusCode();
        var browser = await app.LoginByEmailAsync("sara@example.com");
        var userId = await UserIdAsync(browser);
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET phone = '+989120000077', phone_verified_at = now() WHERE id = {userId}");
        app.Time.Advance(TimeSpan.FromMinutes(1));

        var step = await StepAsync(await AuthorizeAsync(browser, Query()));
        var tooEarly = await AuthorizeAsync(browser, Query(), "allow");
        (await DalanApp.AskCodeAsync(browser, "09120000077")).EnsureSuccessStatusCode();
        var smsCode = app.Sms.Sent[^1];
        var wrong = await ProveAsync(browser, "phone", "000000" == smsCode.Code ? "111111" : "000000");
        app.Time.Advance(TimeSpan.FromSeconds(5));
        var proved = await ProveAsync(browser, "phone", smsCode.Code);
        var stepAt = app.Time.GetUtcNow();
        var tokens = await TokensAsync(app, await CodeAsync(browser, Query()), secret);
        var claims = Claims(tokens.GetProperty("id_token").GetString()!);

        Assert.Equal("method", step.GetProperty("reason").GetString());
        Assert.Equal(["prove_phone"], Strings(step.GetProperty("choices")));
        Assert.Equal("+989120000077", step.GetProperty("phone").GetString());
        Assert.Equal("https://shop.sites.test", step.GetProperty("url").GetString());
        Assert.True((await JsonAsync(tooEarly)).TryGetProperty("step", out _));
        Assert.Equal("+989120000077", smsCode.Phone);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, proved.StatusCode);
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString, $"SELECT count(*) FROM identity.sessions WHERE user_id = {userId}"));
        Assert.Equal(["sms", "email"], Strings(claims.GetProperty("amr")));
        Assert.Equal("https://dalanet.ir/acr/phone-authentication", claims.GetProperty("acr").GetString());
        Assert.Equal(stepAt.ToUnixTimeSeconds(), claims.GetProperty("auth_time").GetInt64());
    }

    [Theory]
    [Trait("Rule", "AUTH-58")]
    [InlineData("password")]
    [InlineData("dev")]
    public async Task AUTH58_other_logins_are_not_email_or_phone_proofs(string way)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        (await SetMethodAsync(owner, "EMAIL_AUTHENTICATION")).EnsureSuccessStatusCode();
        var (first, userId) = await app.LoginAsync(phone: "09121230001");
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET email = 'sara@example.com', email_verified_at = now() WHERE id = {userId}");
        var browser = first;
        if (way == "password")
        {
            (await first.PostAsJsonAsync("/api/account/password", new { password = Password }, Cancel)).EnsureSuccessStatusCode();
            browser = app.Browser();
            (await browser.PostAsJsonAsync("/api/auth/password", new { login = "09121230001", password = Password }, Cancel)).EnsureSuccessStatusCode();
        }

        var step = await StepAsync(await AuthorizeAsync(browser, Query()));

        Assert.Equal(["prove_email"], Strings(step.GetProperty("choices")));
        Assert.Equal("sara@example.com", step.GetProperty("email").GetString());
    }

    [Fact]
    [Trait("Rule", "AUTH-58")]
    public async Task AUTH58_an_old_proof_asks_again()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        (await SetMethodAsync(owner, "EMAIL_AUTHENTICATION", 300)).EnsureSuccessStatusCode();
        var browser = await app.LoginByEmailAsync("sara@example.com");

        var fresh = await JsonAsync(await AuthorizeAsync(browser, Query()));
        // Older than the app's 300 seconds, younger than the session token (15 minutes).
        app.Time.Advance(TimeSpan.FromMinutes(6));
        var old = await StepAsync(await AuthorizeAsync(browser, Query(state: "st-2")));

        Assert.True(fresh.TryGetProperty("consent", out _), fresh.ToString());
        Assert.Equal(["prove_email"], Strings(old.GetProperty("choices")));
    }

    [Fact]
    [Trait("Rule", "AUTH-58")]
    public async Task AUTH58_token_refuses_a_code_when_the_method_policy_became_stronger()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var code = await CodeAsync(browser, Query());

        (await SetMethodAsync(owner, "PHONE_AUTHENTICATION")).EnsureSuccessStatusCode();
        var response = await TokenAsync(app, code, secret);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(response));
    }

    // ---- AUTH-59: prompt, max_age, acr_values ----

    [Fact]
    [Trait("Rule", "AUTH-59")]
    [Trait("Rule", "AUTH-68")]
    public async Task AUTH59_prompt_login_asks_a_new_login_and_auth_time_is_that_login()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync(phone: "09121230002");
        app.Time.Advance(TimeSpan.FromMinutes(5));
        var query = Query() + "&prompt=login";

        var first = await AuthorizeAsync(browser, query);
        app.Time.Advance(TimeSpan.FromSeconds(10));
        (await browser.PostAsJsonAsync("/api/dev/login", new { phone = "09121230002", name = "Sara" }, Cancel)).EnsureSuccessStatusCode();
        var loggedIn = app.Time.GetUtcNow();
        app.Time.Advance(TimeSpan.FromSeconds(2));
        var tokens = await TokensAsync(app, await CodeAsync(browser, query), secret);

        Assert.Equal(HttpStatusCode.Forbidden, first.StatusCode);
        Assert.Equal("login_again", await ErrorCodeAsync(first));
        Assert.Equal(loggedIn.ToUnixTimeSeconds(), Claims(tokens.GetProperty("id_token").GetString()!).GetProperty("auth_time").GetInt64());
    }

    [Fact]
    [Trait("Rule", "AUTH-59")]
    public async Task AUTH59_max_age_older_than_the_login_asks_a_new_login()
    {
        await using var app = await StartSitesAsync(postgres);
        await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        app.Time.Advance(TimeSpan.FromMinutes(10));

        var old = await AuthorizeAsync(browser, Query() + "&max_age=300");
        var fine = await JsonAsync(await AuthorizeAsync(browser, Query(state: "st-2") + "&max_age=3600"));
        var bad = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(state: "st-3") + "&max_age=-1")));

        Assert.Equal("login_again", await ErrorCodeAsync(old));
        Assert.True(fine.TryGetProperty("consent", out _), fine.ToString());
        Assert.Equal("invalid_request", bad["error"]);
    }

    [Fact]
    [Trait("Rule", "AUTH-59")]
    [Trait("Rule", "AUTH-57")]
    public async Task AUTH59_acr_values_only_make_it_stronger()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app, "shop");
        (await SetMethodAsync(owner, "PHONE_AUTHENTICATION")).EnsureSuccessStatusCode();
        var (browser, _) = await app.LoginAsync();
        string Acr(string name, string state) => Query(state: state) + "&acr_values=" + Uri.EscapeDataString($"{Issuer}/acr/{name}");

        var weaker = await StepAsync(await AuthorizeAsync(browser, Acr("any-supported-method", "st-1")));
        (await SetMethodAsync(owner, "ANY_SUPPORTED_METHOD")).EnsureSuccessStatusCode();
        var stronger = await StepAsync(await AuthorizeAsync(browser, Acr("phone-authentication", "st-2")));
        var unknown = await JsonAsync(await AuthorizeAsync(browser, Acr("nothing", "st-3")));

        Assert.Equal(["prove_phone"], Strings(weaker.GetProperty("choices")));
        Assert.Equal(["prove_phone"], Strings(stronger.GetProperty("choices")));
        Assert.True(unknown.TryGetProperty("consent", out _), unknown.ToString());
    }

    [Fact]
    [Trait("Rule", "AUTH-59")]
    [Trait("Rule", "AUTH-68")]
    public async Task AUTH59_discovery_lists_acr_amr_and_no_claims_parameter()
    {
        await using var app = await StartSitesAsync(postgres);

        var discovery = await NoJar(app).GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", Cancel);

        Assert.Equal(MethodPolicies.AllNames.Select(name => MethodPolicies.Acr(Issuer, MethodPolicies.Parse(name)!.Value)),
            Strings(discovery.GetProperty("acr_values_supported")));
        Assert.False(discovery.GetProperty("claims_parameter_supported").GetBoolean());
        Assert.Equal(["pwd", "sms", "email", "github", "google", "otp", "totp", "mfa"], Strings(discovery.GetProperty("amr_values_supported")));
        foreach (var claim in new[] { "auth_time", "acr", "amr" }) Assert.Contains(claim, Strings(discovery.GetProperty("claims_supported")));
    }

    // ---- AUTH-68: the proof log ----

    [Fact]
    [Trait("Rule", "AUTH-68")]
    public async Task AUTH68_a_password_and_totp_login_then_a_trusted_device()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (first, _) = await app.LoginAsync(phone: "09121230003");
        (await first.PostAsJsonAsync("/api/account/password", new { password = Password }, Cancel)).EnsureSuccessStatusCode();
        var (totp, _) = await app.TurnOnTotpAsync(first);
        app.Time.Advance(TimeSpan.FromSeconds(30));
        var browser = app.Browser();

        var ticket = (await JsonAsync(await browser.PostAsJsonAsync("/api/auth/password",
            new { login = "09121230003", password = Password }, Cancel))).GetProperty("ticket").GetString();
        (await browser.PostAsJsonAsync("/api/auth/totp", new { ticket, code = app.TotpCode(totp), trust = true }, Cancel)).EnsureSuccessStatusCode();
        var withCode = Claims((await TokensAsync(app, await CodeAsync(browser, Query()), secret)).GetProperty("id_token").GetString()!);
        app.Time.Advance(TimeSpan.FromMinutes(1));
        var again = await browser.PostAsJsonAsync("/api/auth/password", new { login = "09121230003", password = Password }, Cancel);
        var trusted = Claims((await TokensAsync(app, await CodeAsync(browser, Query(state: "st-2")), secret)).GetProperty("id_token").GetString()!);

        Assert.Equal(["pwd", "otp", "totp", "mfa"], Strings(withCode.GetProperty("amr")));
        Assert.False((await JsonAsync(again)).TryGetProperty("ticket", out _));
        Assert.Equal(["pwd"], Strings(trusted.GetProperty("amr")));
        Assert.Equal("https://dalanet.ir/acr/any-supported-method", trusted.GetProperty("acr").GetString());
    }

    // ---- AUTH-60: missing steps of the account (A, B, C) ----

    [Fact]
    [Trait("Rule", "AUTH-60")]
    public async Task AUTH60_A_no_email_then_an_email_and_its_code_and_the_app_gets_a_code_at_once()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        await SetAccountAsync(owner, "VERIFIED_EMAIL");
        var (browser, _) = await app.LoginAsync();

        var step = await StepAsync(await AuthorizeAsync(browser, Query()));
        (await DalanApp.AskEmailCodeAsync(browser, "sara@example.com")).EnsureSuccessStatusCode();
        var added = await browser.PostAsJsonAsync("/api/account/email",
            new { email = "sara@example.com", code = app.Email.Sent[^1].Code, no_merge = true }, Cancel);
        var next = await JsonAsync(await AuthorizeAsync(browser, Query()));
        var back = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(), "allow")));

        Assert.Equal("account", step.GetProperty("reason").GetString());
        Assert.Equal(["add_email"], Strings(step.GetProperty("choices")));
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        Assert.True(next.TryGetProperty("consent", out _), next.ToString());
        var tokens = await TokensAsync(app, back["code"], secret);
        Assert.Contains("email", Strings(Claims(tokens.GetProperty("id_token").GetString()!).GetProperty("amr")));
    }

    [Fact]
    [Trait("Rule", "AUTH-60")]
    public async Task AUTH60_B_an_unverified_phone_is_offered_and_the_login_goes_on_after_its_code()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        await SetAccountAsync(owner, "VERIFIED_PHONE");
        var browser = await app.LoginByEmailAsync("sara@example.com");
        var userId = await UserIdAsync(browser);
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET unverified_phone = '+989120000088' WHERE id = {userId}");

        var step = await StepAsync(await AuthorizeAsync(browser, Query()));
        (await DalanApp.AskCodeAsync(browser, "09120000088")).EnsureSuccessStatusCode();
        var added = await browser.PostAsJsonAsync("/api/account/phone",
            new { phone = "09120000088", code = app.Sms.Sent[^1].Code, no_merge = true }, Cancel);
        var next = await JsonAsync(await AuthorizeAsync(browser, Query()));

        Assert.Equal(["add_phone"], Strings(step.GetProperty("choices")));
        Assert.Equal("+989120000088", step.GetProperty("phone").GetString());
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        Assert.True(next.TryGetProperty("consent", out _), next.ToString());
    }

    [Fact]
    [Trait("Rule", "AUTH-60")]
    public async Task AUTH60_C_only_the_missing_part_is_asked()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        await SetAccountAsync(owner, "VERIFIED_EMAIL_AND_PHONE");
        var browser = await app.LoginByEmailAsync("sara@example.com");

        var step = await StepAsync(await AuthorizeAsync(browser, Query()));

        Assert.Equal("account", step.GetProperty("reason").GetString());
        Assert.Equal(["add_phone"], Strings(step.GetProperty("choices")));
    }

    [Fact]
    [Trait("Rule", "AUTH-60")]
    public async Task AUTH60_either_offers_both_ways()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        await SetAccountAsync(owner, "VERIFIED_EMAIL_OR_PHONE");
        var (browser, userId) = await app.LoginAsync();
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET email = 'u@example.com', email_verified_at = NULL, phone = NULL, phone_verified_at = NULL WHERE id = {userId}");

        var step = await StepAsync(await AuthorizeAsync(browser, Query()));
        app.Sms.IsOn = false;
        var noSms = await StepAsync(await AuthorizeAsync(browser, Query(state: "st-2")));

        Assert.Equal(["prove_email", "add_phone"], Strings(step.GetProperty("choices")));
        Assert.Equal(["prove_email"], Strings(noSms.GetProperty("choices")));
    }

    [Fact]
    [Trait("Rule", "AUTH-60")]
    public async Task AUTH60_a_contact_of_another_account_is_refused_and_nothing_is_merged()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        await SetAccountAsync(owner, "VERIFIED_EMAIL");
        await app.LoginByEmailAsync("taken@example.com", "Other");
        var (browser, userId) = await app.LoginAsync();
        // Past the wait between two codes to one address (the other account's login sent one).
        app.Time.Advance(TimeSpan.FromSeconds(61));

        (await DalanApp.AskEmailCodeAsync(browser, "taken@example.com")).EnsureSuccessStatusCode();
        var refused = await browser.PostAsJsonAsync("/api/account/email",
            new { email = "taken@example.com", code = app.Email.Sent[^1].Code, no_merge = true }, Cancel);
        var still = await StepAsync(await AuthorizeAsync(browser, Query()));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("contact_in_use", await ErrorCodeAsync(refused));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.pending_merges"));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.merges"));
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM identity.users WHERE id = {userId} AND email IS NULL"));
        Assert.Equal(["add_email"], Strings(still.GetProperty("choices")));
    }

    [Fact]
    [Trait("Rule", "AUTH-60")]
    public async Task AUTH60_a_step_up_code_proves_only_the_own_contact()
    {
        await using var app = await StartSitesAsync(postgres);
        var (browser, userId) = await app.LoginAsync();
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET email = 'own@example.com', email_verified_at = NULL WHERE id = {userId}");

        (await DalanApp.AskEmailCodeAsync(browser, "someone@example.com")).EnsureSuccessStatusCode();
        var other = await ProveAsync(browser, "email", app.Email.Sent[^1].Code);
        (await DalanApp.AskEmailCodeAsync(browser, "own@example.com")).EnsureSuccessStatusCode();
        var own = await ProveAsync(browser, "email", app.Email.Sent[^1].Code);

        Assert.Equal("wrong_code", await ErrorCodeAsync(other));
        Assert.Equal(HttpStatusCode.NoContent, own.StatusCode);
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM identity.users WHERE id = {userId} AND email_verified_at IS NOT NULL"));
    }

    // ---- AUTH-69: E cancel, F prompt=none, the loop guard ----

    [Fact]
    [Trait("Rule", "AUTH-69")]
    public async Task AUTH69_E_cancel_returns_access_denied_with_the_same_state()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        await SetAccountAsync(owner, "VERIFIED_EMAIL");
        var (browser, _) = await app.LoginAsync();

        await StepAsync(await AuthorizeAsync(browser, Query(state: "keep-me")));
        var back = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(state: "keep-me"), "deny")));

        Assert.Equal("access_denied", back["error"]);
        Assert.Equal("keep-me", back["state"]);
        Assert.False(back.ContainsKey("code"));
        Assert.Equal(0, await CodesAsync(app));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_consents"));
    }

    [Fact]
    [Trait("Rule", "AUTH-69")]
    public async Task AUTH69_F_prompt_none_never_shows_a_screen()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var silent = Query() + "&prompt=none";

        var noConsent = Params(await RedirectAsync(await AuthorizeAsync(browser, silent)));
        var noSession = Params(await RedirectAsync(await AuthorizeAsync(app.Browser(), silent)));
        await SetAccountAsync(owner, "VERIFIED_EMAIL");
        var unmet = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(state: "st-2") + "&prompt=none")));
        var mixed = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(state: "st-3") + "&prompt=none%20login")));

        Assert.Equal("consent_required", noConsent["error"]);
        Assert.Equal("login_required", noSession["error"]);
        Assert.Equal("interaction_required", unmet["error"]);
        Assert.Equal("st-2", unmet["state"]);
        Assert.Equal("invalid_request", mixed["error"]);
        Assert.Equal(0, await CodesAsync(app));
    }

    [Fact]
    [Trait("Rule", "AUTH-69")]
    public async Task AUTH69_a_step_that_keeps_failing_ends_with_access_denied()
    {
        await using var app = await StartSitesAsync(postgres, ("Identity:OAuthStepTries", "3"));
        var (owner, _) = await ClientAsync(app);
        await SetAccountAsync(owner, "VERIFIED_EMAIL");
        var (browser, _) = await app.LoginAsync();

        for (var round = 0; round < 3; round++) await StepAsync(await AuthorizeAsync(browser, Query()));
        var back = Params(await RedirectAsync(await AuthorizeAsync(browser, Query())));
        var fresh = await StepAsync(await AuthorizeAsync(browser, Query(state: "another")));

        Assert.Equal("access_denied", back["error"]);
        Assert.Equal("st-1", back["state"]);
        Assert.Equal(["add_email"], Strings(fresh.GetProperty("choices")));
    }

    // ---- the migration ----

    [Fact]
    [Trait("Rule", "AUTH-58")]
    [Trait("Rule", "AUTH-68")]
    public async Task AUTH58_migration_keeps_old_clients_any_method_gives_sessions_their_proof_and_rolls_back()
    {
        const string Before = "20261218120000_OAuthAccountPolicy";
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
                    VALUES ('shop', 1, '\x00', now(), 'VERIFIED_EMAIL'), ('blog', 1, '\x01', now(), 'ANY_DALAN_ACCOUNT');
                INSERT INTO identity.sessions (user_id, token_hash, method, created_at, rotated_at, expires_at, browser, os)
                    VALUES (1, '\x02', 'sms', '2026-12-01T10:00:00Z', now(), now() + interval '1 day', '', '');
                """, Cancel);
        }

        await using (var db = new IdentityDb(options)) await db.Database.MigrateAsync(Cancel);

        Assert.Equal(2, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM identity.oauth_clients WHERE method_policy = 'ANY_SUPPORTED_METHOD' AND max_auth_age IS NULL"));
        Assert.Equal("VERIFIED_EMAIL", await PostgresServer.ScalarAsync<string>(database,
            "SELECT account_policy FROM identity.oauth_clients WHERE client_id = 'shop'"));
        Assert.Equal("sms 2026-12-01 10:00", await PostgresServer.ScalarAsync<string>(database,
            "SELECT method || ' ' || to_char(proved_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI') FROM identity.session_proofs"));
        var bad = await Assert.ThrowsAsync<PostgresException>(() => PostgresServer.ExecuteAsync(database,
            "UPDATE identity.oauth_clients SET method_policy = 'SMS_ONLY' WHERE client_id = 'shop'"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, bad.SqlState);
        await Assert.ThrowsAsync<PostgresException>(() => PostgresServer.ExecuteAsync(database,
            "UPDATE identity.oauth_clients SET max_auth_age = 0 WHERE client_id = 'shop'"));
        await PostgresServer.ExecuteAsync(database, "DELETE FROM identity.sessions");
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database, "SELECT count(*) FROM identity.session_proofs"));

        await using (var db = new IdentityDb(options)) await db.GetService<IMigrator>().MigrateAsync(Before, Cancel);

        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM information_schema.columns WHERE table_name = 'oauth_clients' AND column_name IN ('method_policy', 'max_auth_age')"));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM information_schema.tables WHERE table_name IN ('session_proofs', 'oauth_requests')"));
        Assert.Equal(2, await PostgresServer.ScalarAsync<long>(database, "SELECT count(*) FROM identity.oauth_clients"));
    }

    // ---- helpers ----

    private static Task<HttpResponseMessage> SetMethodAsync(HttpClient owner, string? policy, int? maxAuthAge = null, string site = "shop") =>
        owner.PutAsJsonAsync($"/api/oauth/clients/{site}/method-policy", new { method_policy = policy, max_auth_age = maxAuthAge }, Cancel);

    private static async Task SetAccountAsync(HttpClient owner, string policy, string site = "shop") =>
        (await owner.PutAsJsonAsync($"/api/oauth/clients/{site}/account-policy", new { account_policy = policy }, Cancel)).EnsureSuccessStatusCode();

    private static Task<HttpResponseMessage> ProveAsync(HttpClient browser, string kind, string code) =>
        browser.PostAsJsonAsync("/api/account/proof", new { kind, code }, Cancel);

    private static Task<string> MethodAsync(DalanApp app) =>
        PostgresServer.ScalarAsync<string>(app.ConnectionString, "SELECT method_policy FROM identity.oauth_clients WHERE client_id = 'shop'");

    private static Task<long> CodesAsync(DalanApp app) =>
        PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_codes");

    private static async Task<long> UserIdAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<JsonElement>("/api/me", Cancel)).GetProperty("id").GetInt64();

    /// <summary>The step of an answer that asks for one (AUTH-60); fails for any other answer.</summary>
    private static async Task<JsonElement> StepAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.True(body.TryGetProperty("step", out var step), body.ToString());
        return step;
    }

    private static List<string> Strings(JsonElement array) => [.. array.EnumerateArray().Select(item => item.GetString()!)];
}
