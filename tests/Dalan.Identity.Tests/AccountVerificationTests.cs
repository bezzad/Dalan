using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Identity.Contracts;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dalan.Identity.Tests.Http;

namespace Dalan.Identity.Tests;

/// <summary>AUTH-47 to AUTH-50: names and national id, proven and unproven phone and email, the email link, the id check.</summary>
public class AccountVerificationTests(PostgresServer postgres)
{
    private const string Email = "sara@example.com";

    private static async Task<JsonElement> MeAsync(HttpClient browser) => await JsonAsync(await browser.GetAsync("/api/me", Cancel));

    private static string Token(string link) => Uri.UnescapeDataString(link[(link.IndexOf("token=", StringComparison.Ordinal) + 6)..]);

    [Fact]
    [Trait("Rule", "AUTH-47")]
    public async Task AUTH47_name_and_national_id_are_saved_with_persian_digits()
    {
        await using var app = await StartAsync(postgres);
        var (browser, _) = await app.LoginAsync();

        var response = await browser.PutAsJsonAsync("/api/account/profile",
            new { first_name = "سارا", last_name = "رضایی", national_id = "۰۰۱۲۳۴۵۶۷۹" }, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await MeAsync(browser);
        Assert.Equal("سارا", me.GetProperty("first_name").GetString());
        Assert.Equal("رضایی", me.GetProperty("last_name").GetString());
        Assert.Equal("0012345679", me.GetProperty("national_id").GetString());
    }

    [Theory]
    [Trait("Rule", "AUTH-47")]
    [InlineData("1234567890")]
    [InlineData("1111111111")]
    [InlineData("12345")]
    public async Task AUTH47_a_bad_national_id_is_refused(string nationalId)
    {
        await using var app = await StartAsync(postgres);
        var (browser, _) = await app.LoginAsync();

        var response = await browser.PutAsJsonAsync("/api/account/profile", new { national_id = nationalId }, Cancel);

        Assert.Equal((HttpStatusCode.BadRequest, "bad_national_id"), (response.StatusCode, await ErrorCodeAsync(response)));
        Assert.Equal(JsonValueKind.Null, (await MeAsync(browser)).GetProperty("national_id").ValueKind);
    }

    [Fact]
    [Trait("Rule", "AUTH-48")]
    public async Task AUTH48_a_logged_in_phone_is_proven_and_an_unproven_email_is_no_way_to_log_in()
    {
        await using var app = await StartAsync(postgres);
        var (browser, userId) = await app.LoginAsync();
        (await browser.PostAsJsonAsync("/api/account/email", new { email = Email }, Cancel)).EnsureSuccessStatusCode();

        var me = await MeAsync(browser);
        Assert.True(me.GetProperty("phone_verified").GetBoolean());
        Assert.False(me.GetProperty("email_verified").GetBoolean());
        Assert.Equal(Email, me.GetProperty("unverified_email").GetString());
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM identity.users WHERE id = {userId} AND phone_verified_at IS NOT NULL"));

        // A code login with the address does not reach the account that only wrote it down.
        var other = await app.LoginByEmailAsync(Email);
        Assert.NotEqual(userId, (await MeAsync(other)).GetProperty("id").GetInt64());
    }

    [Fact]
    [Trait("Rule", "AUTH-49")]
    [Trait("Rule", "ADM-04")]
    public async Task AUTH49_the_link_proves_the_email_once()
    {
        await using var app = await StartAsync(postgres);
        var (browser, _) = await app.LoginAsync();
        DalanApp.From(browser, "203.0.113.7:51000");
        (await browser.PostAsJsonAsync("/api/account/email", new { email = Email }, Cancel)).EnsureSuccessStatusCode();
        var (to, link) = app.Email.Links[^1];
        Assert.Equal(Email, to);
        Assert.Contains("/verify-email?token=", link, StringComparison.Ordinal);
        // Nothing but the link goes to the unproven address.
        Assert.Empty(app.Email.Sent);
        // ADM-04: the sent link is recorded with its address, like an email code.
        Assert.Contains($"Email {Email} 203.0.113.7 51000", await app.AccessLogAsync());

        // The link works with no session, for instance on another device.
        var anyone = app.Browser();
        var first = await anyone.PostAsJsonAsync("/api/auth/email/link", new { token = Token(link) }, Cancel);
        var second = await anyone.PostAsJsonAsync("/api/auth/email/link", new { token = Token(link) }, Cancel);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal((HttpStatusCode.BadRequest, "bad_link"), (second.StatusCode, await ErrorCodeAsync(second)));
        var me = await MeAsync(browser);
        Assert.Equal(Email, me.GetProperty("email").GetString());
        Assert.True(me.GetProperty("email_verified").GetBoolean());
        Assert.Equal(JsonValueKind.Null, me.GetProperty("unverified_email").ValueKind);
    }

    [Fact]
    [Trait("Rule", "AUTH-49")]
    public async Task AUTH49_an_old_link_is_refused()
    {
        await using var app = await StartAsync(postgres);
        var (browser, userId) = await app.LoginAsync();
        (await browser.PostAsJsonAsync("/api/account/email", new { email = Email }, Cancel)).EnsureSuccessStatusCode();
        app.Time.Advance(TimeSpan.FromHours(49));

        var response = await app.Browser().PostAsJsonAsync("/api/auth/email/link", new { token = Token(app.Email.Links[^1].Link) }, Cancel);

        Assert.Equal((HttpStatusCode.BadRequest, "bad_link"), (response.StatusCode, await ErrorCodeAsync(response)));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            $"SELECT count(*) FROM identity.users WHERE id = {userId} AND email IS NOT NULL"));
    }

    [Fact]
    [Trait("Rule", "AUTH-49")]
    public async Task AUTH49_a_link_to_an_email_of_another_account_makes_a_pending_merge_in_its_session()
    {
        await using var app = await StartAsync(postgres);
        await app.LoginByEmailAsync(Email);
        var (browser, _) = await app.LoginAsync();
        (await browser.PostAsJsonAsync("/api/account/email", new { email = Email }, Cancel)).EnsureSuccessStatusCode();
        var token = Token(app.Email.Links[^1].Link);

        var away = await app.Browser().PostAsJsonAsync("/api/auth/email/link", new { token }, Cancel);
        var here = await browser.PostAsJsonAsync("/api/auth/email/link", new { token }, Cancel);

        Assert.Equal((HttpStatusCode.Conflict, "log_in_to_merge"), (away.StatusCode, await ErrorCodeAsync(away)));
        Assert.Equal((HttpStatusCode.Conflict, "merge_needed"), (here.StatusCode, await ErrorCodeAsync(here)));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/account/merge", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-39")]
    public async Task AUTH39_a_new_email_user_is_a_builder_with_no_phone()
    {
        await using var app = await StartAsync(postgres, ("Identity:AutoBuilder", "true"));

        var browser = await app.LoginByEmailAsync(Email);

        Assert.Equal("approved", (await MeAsync(browser)).GetProperty("builder").GetString());
    }

    [Fact]
    [Trait("Rule", "AUTH-50")]
    public async Task AUTH50_with_the_check_on_a_site_needs_a_matching_national_id()
    {
        await using var app = await StartAsync(postgres, ("Identity:NationalIdCheck", "true"));
        var userId = await app.AddUserAsync();
        var users = app.Services.GetRequiredService<IUserDirectory>();

        var none = (await users.GetAccessAsync(userId, Cancel)).SiteRefusal;
        await PostgresServer.ExecuteAsync(app.ConnectionString, $"UPDATE identity.users SET national_id = '0012345679' WHERE id = {userId}");
        var match = (await users.GetAccessAsync(userId, Cancel)).SiteRefusal;
        await PostgresServer.ExecuteAsync(app.ConnectionString, $"UPDATE identity.users SET national_id_check = 'no_match' WHERE id = {userId}");
        var noMatch = (await users.GetAccessAsync(userId, Cancel)).SiteRefusal;

        Assert.Equal("national_id_required", none);
        Assert.Null(match);
        Assert.Equal("national_id_mismatch", noMatch);
    }

    [Fact]
    [Trait("Rule", "AUTH-50")]
    public async Task AUTH50_with_the_check_off_a_proven_phone_is_enough()
    {
        await using var app = await StartAsync(postgres);
        var userId = await app.AddUserAsync();

        Assert.Null((await app.Services.GetRequiredService<IUserDirectory>().GetAccessAsync(userId, Cancel)).SiteRefusal);
    }
}
