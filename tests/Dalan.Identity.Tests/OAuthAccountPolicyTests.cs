using System.Net;
using System.Net.Http.Json;
using Dalan.Identity.Data;
using Dalan.Identity.OAuth;
using Dalan.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using static Dalan.Identity.Tests.Http;
using static Dalan.Identity.Tests.OAuth;

namespace Dalan.Identity.Tests;

/// <summary>AUTH-57: the account policy of a client: the truth table, the check at authorize and token, the save, the migration.</summary>
public class OAuthAccountPolicyTests(PostgresServer postgres)
{
    private const ContactState No = ContactState.None;
    private const ContactState Un = ContactState.Unverified;
    private const ContactState Ok = ContactState.Verified;

    /// <summary>
    /// The full truth table: 3 email states × 3 phone states × 5 policies. Columns: ANY, EMAIL, PHONE, EMAIL_OR_PHONE,
    /// EMAIL_AND_PHONE.
    /// </summary>
    public static TheoryData<ContactState, ContactState, bool, bool, bool, bool, bool> Table => new()
    {
        { No, No, true, false, false, false, false },
        { No, Un, true, false, false, false, false },
        { No, Ok, true, false, true, true, false },
        { Un, No, true, false, false, false, false },
        { Un, Un, true, false, false, false, false },
        { Un, Ok, true, false, true, true, false },
        { Ok, No, true, true, false, true, false },
        { Ok, Un, true, true, false, true, false },
        { Ok, Ok, true, true, true, true, true },
    };

    [Theory]
    [Trait("Rule", "AUTH-57")]
    [MemberData(nameof(Table))]
    public void AUTH57_truth_table(ContactState email, ContactState phone, bool any, bool mail, bool tel, bool either, bool both)
    {
        Assert.Equal(any, AccountPolicies.IsMet(AccountPolicy.AnyDalanAccount, email, phone));
        Assert.Equal(mail, AccountPolicies.IsMet(AccountPolicy.VerifiedEmail, email, phone));
        Assert.Equal(tel, AccountPolicies.IsMet(AccountPolicy.VerifiedPhone, email, phone));
        Assert.Equal(either, AccountPolicies.IsMet(AccountPolicy.VerifiedEmailOrPhone, email, phone));
        Assert.Equal(both, AccountPolicies.IsMet(AccountPolicy.VerifiedEmailAndPhone, email, phone));
    }

    [Fact]
    [Trait("Rule", "AUTH-57")]
    public void AUTH57_counts_of_the_truth_table_and_the_names()
    {
        ContactState[] states = [No, Un, Ok];
        var pairs = (from e in states from p in states select (e, p)).ToList();
        int Met(AccountPolicy policy) => pairs.Count(pair => AccountPolicies.IsMet(policy, pair.e, pair.p));

        var counts = Enum.GetValues<AccountPolicy>().Select(Met).ToList();
        Assert.Equal([9, 3, 3, 5, 1], counts);
        var names = AccountPolicies.AllNames.ToList();
        Assert.Equal(["ANY_DALAN_ACCOUNT", "VERIFIED_EMAIL", "VERIFIED_PHONE", "VERIFIED_EMAIL_OR_PHONE", "VERIFIED_EMAIL_AND_PHONE"], names);
        foreach (var policy in Enum.GetValues<AccountPolicy>()) Assert.Equal(policy, AccountPolicies.Parse(AccountPolicies.Name(policy)));
        Assert.Null(AccountPolicies.Parse("VERIFIED_ANYTHING"));
        Assert.Null(AccountPolicies.Parse("verified_email"));
        Assert.Null(AccountPolicies.Parse(" VERIFIED_EMAIL"));
        Assert.Null(AccountPolicies.Parse(null));
        Assert.Equal(AccountPolicy.AnyDalanAccount, AccountPolicies.Default);
    }

    [Fact]
    [Trait("Rule", "AUTH-57")]
    [Trait("Rule", "AUTH-48")]
    public void AUTH57_an_unverified_contact_is_read_from_the_account()
    {
        var user = new Dalan.Identity.Users.User { DisplayName = "Sara", Phone = "+989120000001", PhoneVerifiedAt = DateTimeOffset.UnixEpoch, UnverifiedEmail = "s@example.com" };

        Assert.Equal(ContactState.Verified, AccountPolicies.PhoneOf(user));
        Assert.Equal(ContactState.Unverified, AccountPolicies.EmailOf(user));
        Assert.False(AccountPolicies.IsMet(AccountPolicy.VerifiedEmail, user));
        Assert.True(AccountPolicies.IsMet(AccountPolicy.VerifiedEmailOrPhone, user));
        user.Email = "s@example.com";
        Assert.Equal(ContactState.Unverified, AccountPolicies.EmailOf(user));
        user.EmailVerifiedAt = DateTimeOffset.UnixEpoch;
        Assert.True(AccountPolicies.IsMet(AccountPolicy.VerifiedEmailAndPhone, user));
    }

    [Fact]
    [Trait("Rule", "AUTH-57")]
    public async Task AUTH57_a_new_client_is_any_account_and_the_owner_changes_it()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, userId) = await OwnerAsync(app, "shop");
        var made = await owner.PostAsJsonAsync("/api/oauth/clients", new { site = "shop" }, Cancel);
        var (other, _) = await app.LoginAsync("Other");

        var set = await SetAsync(owner, "VERIFIED_EMAIL_AND_PHONE");
        var notYours = await SetAsync(other, "ANY_DALAN_ACCOUNT");
        var list = await JsonAsync(await owner.GetAsync("/api/oauth/clients", Cancel));

        Assert.Equal("ANY_DALAN_ACCOUNT", (await JsonAsync(made)).GetProperty("account_policy").GetString());
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal("VERIFIED_EMAIL_AND_PHONE", (await JsonAsync(set)).GetProperty("account_policy").GetString());
        Assert.Equal(HttpStatusCode.NotFound, notYours.StatusCode);
        Assert.Equal("VERIFIED_EMAIL_AND_PHONE", list.GetProperty("clients")[0].GetProperty("account_policy").GetString());
        Assert.Equal($"{userId} site shop VERIFIED_EMAIL_AND_PHONE", await PostgresServer.ScalarAsync<string>(app.ConnectionString,
            "SELECT user_id || ' ' || target || ' ' || detail FROM admin.audit_log WHERE action = 'oauth.account_policy'"));
    }

    [Theory]
    [Trait("Rule", "AUTH-57")]
    [Trait("Rule", "AUTH-67")]
    [InlineData("VERIFIED_ANYTHING")]
    [InlineData("verified_email")]
    [InlineData("")]
    [InlineData(null)]
    public async Task AUTH57_an_unknown_value_is_refused_and_nothing_changes(string? value)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        await SetAsync(owner, "VERIFIED_PHONE");

        var response = await SetAsync(owner, value);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_account_policy", await ErrorCodeAsync(response));
        Assert.Equal("VERIFIED_PHONE", await PolicyAsync(app));
    }

    [Theory]
    [Trait("Rule", "AUTH-57")]
    [Trait("Rule", "AUTH-60")]
    [InlineData("VERIFIED_EMAIL", "add_email", ContactState.None, ContactState.Verified, false)]
    [InlineData("VERIFIED_EMAIL", "add_email", ContactState.Unverified, ContactState.Verified, false)]
    [InlineData("VERIFIED_PHONE", "add_phone", ContactState.Verified, ContactState.Unverified, false)]
    [InlineData("VERIFIED_PHONE", "add_phone", ContactState.Verified, ContactState.None, false)]
    [InlineData("VERIFIED_EMAIL_OR_PHONE", "prove_email add_phone", ContactState.Unverified, ContactState.Unverified, true)]
    [InlineData("VERIFIED_EMAIL_AND_PHONE", "add_phone", ContactState.Verified, ContactState.Unverified, false)]
    [InlineData("VERIFIED_EMAIL_AND_PHONE", "add_email", ContactState.None, ContactState.Verified, false)]
    public async Task AUTH57_authorize_makes_no_code_for_an_account_that_misses_the_policy(
        string policy, string choices, ContactState email, ContactState phone, bool unprovenEmail)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        await SetAsync(owner, policy);
        var (browser, userId) = await app.LoginAsync();
        await ContactsAsync(app, userId, email, phone, unprovenEmail);

        var ask = await JsonAsync(await AuthorizeAsync(browser, Query()));
        var allow = await JsonAsync(await AuthorizeAsync(browser, Query(), "allow"));

        // AUTH-60: the missing step of the account, on Dalan's page; nothing for the app yet.
        Assert.Equal("account", ask.GetProperty("step").GetProperty("reason").GetString());
        Assert.Equal(choices.Split(' '), ask.GetProperty("step").GetProperty("choices").EnumerateArray().Select(c => c.GetString()));
        Assert.True(allow.TryGetProperty("step", out _), allow.ToString());
        Assert.Equal(0, await CodesAsync(app));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_consents"));
    }

    [Fact]
    [Trait("Rule", "AUTH-57")]
    public async Task AUTH57_a_request_cannot_weaken_the_policy()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        await SetAsync(owner, "VERIFIED_PHONE");
        var (browser, userId) = await app.LoginAsync();
        await ContactsAsync(app, userId, Ok, Un);
        var weaker = Query(scope: "openid") + "&acr_values=" + Uri.EscapeDataString("https://dalanet.ir/acr/any-supported-method")
            + "&claims=" + Uri.EscapeDataString("{\"id_token\":{\"phone_number_verified\":{\"essential\":false}}}")
            + "&account_policy=ANY_DALAN_ACCOUNT";

        var asked = await JsonAsync(await AuthorizeAsync(browser, weaker, "allow"));
        var silent = Params(await RedirectAsync(await AuthorizeAsync(browser, weaker.Replace("st-1", "st-2", StringComparison.Ordinal)
            + "&prompt=none&max_age=0", "allow")));

        Assert.Equal("account", asked.GetProperty("step").GetProperty("reason").GetString());
        Assert.False(silent.ContainsKey("code"));
        Assert.True(silent["error"] is "interaction_required" or "login_required", silent["error"]);
        Assert.Equal(0, await CodesAsync(app));
    }

    [Theory]
    [Trait("Rule", "AUTH-57")]
    [InlineData("ANY_DALAN_ACCOUNT", ContactState.Unverified, ContactState.Verified)]
    [InlineData("ANY_DALAN_ACCOUNT", ContactState.Verified, ContactState.None)]
    [InlineData("VERIFIED_EMAIL", ContactState.Verified, ContactState.Unverified)]
    [InlineData("VERIFIED_PHONE", ContactState.None, ContactState.Verified)]
    [InlineData("VERIFIED_EMAIL_OR_PHONE", ContactState.Unverified, ContactState.Verified)]
    [InlineData("VERIFIED_EMAIL_AND_PHONE", ContactState.Verified, ContactState.Verified)]
    public async Task AUTH57_an_account_that_meets_the_policy_logs_in(string policy, ContactState email, ContactState phone)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        await SetAsync(owner, policy);
        var (browser, userId) = await app.LoginAsync();
        await ContactsAsync(app, userId, email, phone);

        var tokens = await TokensAsync(app, await CodeAsync(browser, Query()), secret);

        Assert.False(string.IsNullOrEmpty(tokens.GetProperty("id_token").GetString()));
    }

    [Fact]
    [Trait("Rule", "AUTH-57")]
    public async Task AUTH57_token_checks_the_policy_again()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        var (browser, userId) = await app.LoginAsync();
        await ContactsAsync(app, userId, Ok, Ok);
        var stronger = await CodeAsync(browser, Query());
        var removed = await CodeAsync(browser, Query());

        await ContactsAsync(app, userId, No, Ok);
        await SetAsync(owner, "VERIFIED_EMAIL");
        var afterStronger = await TokenAsync(app, stronger, secret);
        await SetAsync(owner, "VERIFIED_PHONE");
        await ContactsAsync(app, userId, Ok, Un);
        var afterRemoved = await TokenAsync(app, removed, secret);

        Assert.Equal(HttpStatusCode.BadRequest, afterStronger.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(afterStronger));
        Assert.Equal(HttpStatusCode.BadRequest, afterRemoved.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(afterRemoved));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_tokens"));
    }

    [Fact]
    [Trait("Rule", "AUTH-57")]
    [Trait("Rule", "AUTH-73")]
    public async Task AUTH57_migration_keeps_old_clients_any_account_and_rolls_back()
    {
        const string Before = "20261202110000_SecurityAlerts";
        var database = await postgres.NewEmptyDatabaseAsync();
        var options = new DbContextOptionsBuilder<IdentityDb>()
            .UseNpgsql(database, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", IdentityDb.Schema))
            .UseSnakeCaseNamingConvention().ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)).Options;
        await using (var db = new IdentityDb(options))
        {
            await db.GetService<IMigrator>().MigrateAsync(Before, Cancel);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO identity.users (phone, display_name, created_at, builder) VALUES ('+989120000001', 'owner', now(), 2);
                INSERT INTO identity.oauth_clients (client_id, owner_user_id, secret_hash, created_at)
                    VALUES ('shop', 1, '\x00', now()), ('blog', 1, '\x01', now());
                """, Cancel);
        }

        await using (var db = new IdentityDb(options)) await db.Database.MigrateAsync(Cancel);

        Assert.Equal(2, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM identity.oauth_clients WHERE account_policy = 'ANY_DALAN_ACCOUNT'"));
        Assert.Equal(2, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM identity.oauth_clients WHERE id_token_alg = 'ES256' AND cardinality(sign_ins) = 0"));
        var bad = await Assert.ThrowsAsync<PostgresException>(() => PostgresServer.ExecuteAsync(database,
            "UPDATE identity.oauth_clients SET account_policy = 'VERIFIED_ANYTHING' WHERE client_id = 'shop'"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, bad.SqlState);
        await Assert.ThrowsAsync<PostgresException>(() => PostgresServer.ExecuteAsync(database,
            "UPDATE identity.oauth_clients SET account_policy = NULL WHERE client_id = 'shop'"));

        await using (var db = new IdentityDb(options)) await db.GetService<IMigrator>().MigrateAsync(Before, Cancel);

        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(database,
            "SELECT count(*) FROM information_schema.columns WHERE table_name = 'oauth_clients' AND column_name IN ('account_policy', 'id_token_alg', 'sign_ins')"));
        Assert.Equal(2, await PostgresServer.ScalarAsync<long>(database, "SELECT count(*) FROM identity.oauth_clients"));
    }

    // ---- AUTH-75: the app asks for an account requirement at authorize ----

    [Fact]
    [Trait("Rule", "AUTH-75")]
    public void AUTH75_the_combined_policy_is_met_exactly_when_both_are()
    {
        ContactState[] states = [No, Un, Ok];
        foreach (var a in Enum.GetValues<AccountPolicy>())
        foreach (var b in Enum.GetValues<AccountPolicy>())
        foreach (var e in states)
        foreach (var p in states)
        {
            Assert.Equal(AccountPolicies.IsMet(a, e, p) && AccountPolicies.IsMet(b, e, p),
                AccountPolicies.IsMet(AccountPolicies.Combine(a, b), e, p));
        }

        Assert.Equal(AccountPolicy.VerifiedEmailAndPhone, AccountPolicies.Combine(AccountPolicy.VerifiedPhone, AccountPolicy.VerifiedEmail));
        Assert.Equal(AccountPolicy.VerifiedEmail, AccountPolicies.Combine(AccountPolicy.VerifiedEmailOrPhone, AccountPolicy.VerifiedEmail));
        Assert.Equal(AccountPolicy.VerifiedPhone, AccountPolicies.Combine(AccountPolicy.AnyDalanAccount, AccountPolicy.VerifiedPhone));
    }

    [Fact]
    [Trait("Rule", "AUTH-75")]
    [Trait("Rule", "AUTH-70")]
    public async Task AUTH75_the_app_asks_for_a_verified_email_and_gets_an_error_or_the_step_never_a_token_to_refuse()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        await SetAsync(owner, "VERIFIED_PHONE");
        var (browser, userId) = await app.LoginAsync();
        await ContactsAsync(app, userId, No, Ok);
        string Asked(string state) => Query(state: state) + "&dalan_account=VERIFIED_EMAIL";

        var silent = Params(await RedirectAsync(await AuthorizeAsync(browser, Asked("st-silent") + "&prompt=none")));
        var step = await JsonAsync(await AuthorizeAsync(browser, Asked("st-step")));
        await ContactsAsync(app, userId, Ok, Ok);
        var tokens = await TokensAsync(app, await CodeAsync(browser, Asked("st-done")), secret);
        var policy = Claims(tokens.GetProperty("id_token").GetString()!).GetProperty($"{Issuer}/policy");
        // userinfo says the same as the ID token.
        var info = await JsonAsync(await UserInfoAsync(app, tokens.GetProperty("access_token").GetString()!));
        // A later login that does not ask is the client's own policy again.
        var plain = Claims((await TokensAsync(app, await CodeAsync(browser, Query(state: "st-plain")), secret)).GetProperty("id_token").GetString()!);

        Assert.Equal("interaction_required", silent["error"]);
        Assert.False(silent.ContainsKey("code"));
        Assert.Equal("account", step.GetProperty("step").GetProperty("reason").GetString());
        Assert.Equal(["add_email"], step.GetProperty("step").GetProperty("choices").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal("VERIFIED_EMAIL_AND_PHONE", policy.GetProperty("account_requirement").GetString());
        Assert.True(policy.GetProperty("account_satisfied").GetBoolean());
        Assert.Equal("VERIFIED_EMAIL_AND_PHONE", info.GetProperty($"{Issuer}/policy").GetProperty("account_requirement").GetString());
        Assert.Equal("VERIFIED_PHONE", plain.GetProperty($"{Issuer}/policy").GetProperty("account_requirement").GetString());
    }

    [Fact]
    [Trait("Rule", "AUTH-75")]
    public async Task AUTH75_a_request_cannot_weaken_and_an_unknown_value_is_invalid_request()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);
        await SetAsync(owner, "VERIFIED_EMAIL_AND_PHONE");
        var (browser, userId) = await app.LoginAsync();
        await ContactsAsync(app, userId, No, Ok);

        var weaker = await JsonAsync(await AuthorizeAsync(browser, Query(state: "st-weak") + "&dalan_account=ANY_DALAN_ACCOUNT", "allow"));
        var unknown = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(state: "st-bad") + "&dalan_account=verified_email")));

        Assert.Equal("account", weaker.GetProperty("step").GetProperty("reason").GetString());
        Assert.Equal("invalid_request", unknown["error"]);
        Assert.Contains("VERIFIED_EMAIL", unknown["error_description"], StringComparison.Ordinal);
        Assert.Equal("st-bad", unknown["state"]);
        Assert.Equal(0, await CodesAsync(app));
    }

    [Fact]
    [Trait("Rule", "AUTH-75")]
    public async Task AUTH75_token_and_refresh_check_the_asked_requirement_again()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, userId) = await app.LoginAsync();
        await ContactsAsync(app, userId, Ok, Ok);
        var first = await CodeAsync(browser, Query(scope: "openid profile offline_access", state: "st-refresh") + "&dalan_account=VERIFIED_EMAIL");
        var tokens = await TokensAsync(app, first, secret);
        var code = await CodeAsync(browser, Query(state: "st-x") + "&dalan_account=VERIFIED_EMAIL");

        await ContactsAsync(app, userId, No, Ok);
        var refused = await TokenAsync(app, code, secret);
        var refresh = await NoJar(app).PostAsync("/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token", ["client_id"] = "shop", ["client_secret"] = secret,
            ["refresh_token"] = tokens.GetProperty("refresh_token").GetString()!,
        }), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("invalid_grant", await ErrorCodeAsync(refused));
        Assert.Equal("invalid_grant", await ErrorCodeAsync(refresh));
    }

    private static Task<HttpResponseMessage> SetAsync(HttpClient owner, string? policy, string site = "shop") =>
        owner.PutAsJsonAsync($"/api/oauth/clients/{site}/account-policy", new { account_policy = policy }, Cancel);

    private static Task<string> PolicyAsync(DalanApp app) =>
        PostgresServer.ScalarAsync<string>(app.ConnectionString, "SELECT account_policy FROM identity.oauth_clients WHERE client_id = 'shop'");

    private static Task<long> CodesAsync(DalanApp app) =>
        PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_codes");

    /// <summary>
    /// Sets the user's email and phone to each state (AUTH-48: unverified lives only in the unverified field). Every account
    /// keeps a phone or an email (ck_users_phone_or_email), so with no verified contact <paramref name="unprovenEmail"/> keeps
    /// an email that Dalan never proved (an old row): it must count as unverified.
    /// </summary>
    private static Task ContactsAsync(DalanApp app, long userId, ContactState email, ContactState phone, bool unprovenEmail = false)
    {
        if (unprovenEmail)
        {
            return PostgresServer.ExecuteAsync(app.ConnectionString, $"""
                UPDATE identity.users SET email = 'u{userId}@example.com', email_verified_at = NULL, unverified_email = NULL,
                    phone = NULL, phone_verified_at = NULL, unverified_phone = '+98912777{userId:D4}' WHERE id = {userId}
                """);
        }

        static string Set(string column, ContactState state, string value) => state switch
        {
            ContactState.Verified => $"{column} = '{value}', {column}_verified_at = now(), unverified_{column} = NULL",
            ContactState.Unverified => $"{column} = NULL, {column}_verified_at = NULL, unverified_{column} = '{value}'",
            _ => $"{column} = NULL, {column}_verified_at = NULL, unverified_{column} = NULL",
        };

        return PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET {Set("email", email, $"u{userId}@example.com")}, {Set("phone", phone, $"+98912777{userId:D4}")} WHERE id = {userId}");
    }
}
