using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;
using static Dalan.Identity.Tests.Http;

namespace Dalan.Identity.Tests;

/// <summary>AUTH-51, AUTH-52: a complete sign-up at the first code login, and an unproven phone.</summary>
public class SignupTests(PostgresServer postgres)
{
    private const string Phone = "09121234567";
    private const string Email = "sara@example.com";

    private Task<DalanApp> StartAsync() => Http.StartAsync(postgres, ("Identity:SignupFields", "username,password,contact"));

    private static async Task<JsonElement> MeAsync(HttpClient browser) => await JsonAsync(await browser.GetAsync("/api/me", Cancel));

    [Fact]
    [Trait("Rule", "AUTH-51")]
    public async Task AUTH51_a_new_number_signs_up_with_username_password_and_an_unproven_email()
    {
        await using var app = await StartAsync();
        var browser = app.Browser();
        (await DalanApp.AskCodeAsync(browser, Phone)).EnsureSuccessStatusCode();
        var code = app.Sms.Sent[^1].Code;

        var bare = await browser.PostAsJsonAsync("/api/auth/sms/verify", new { phone = Phone, code, name = "Sara" }, Cancel);
        var full = await browser.PostAsJsonAsync("/api/auth/sms/verify",
            new { phone = Phone, code, name = "Sara", username = "sara_r", password = "a long password", email = Email }, Cancel);

        Assert.Equal((HttpStatusCode.BadRequest, "signup_required"), (bare.StatusCode, await ErrorCodeAsync(bare)));
        Assert.Equal(HttpStatusCode.OK, full.StatusCode);
        var me = await MeAsync(browser);
        Assert.Equal("sara_r", me.GetProperty("username").GetString());
        Assert.True(me.GetProperty("has_password").GetBoolean());
        Assert.True(me.GetProperty("phone_verified").GetBoolean());
        Assert.Equal(Email, me.GetProperty("unverified_email").GetString());
        Assert.Equal(JsonValueKind.Null, me.GetProperty("email").ValueKind);
        Assert.Equal(Email, app.Email.Links[^1].Email);
    }

    [Fact]
    [Trait("Rule", "AUTH-51")]
    public async Task AUTH51_a_new_email_signs_up_with_an_unproven_phone_and_bad_fields_keep_the_code()
    {
        await using var app = await StartAsync();
        await app.AddUserAsync(username: "taken_name");
        var browser = app.Browser();
        (await DalanApp.AskEmailCodeAsync(browser, Email)).EnsureSuccessStatusCode();
        var code = app.Email.Sent[^1].Code;
        object Body(string username, string password, string phone) => new { email = Email, code, name = "Sara", username, password, phone };

        var taken = await browser.PostAsJsonAsync("/api/auth/email/verify", Body("Taken_Name", "a long password", Phone), Cancel);
        var weak = await browser.PostAsJsonAsync("/api/auth/email/verify", Body("sara_r", "x", Phone), Cancel);
        var badPhone = await browser.PostAsJsonAsync("/api/auth/email/verify", Body("sara_r", "a long password", "123"), Cancel);
        var full = await browser.PostAsJsonAsync("/api/auth/email/verify", Body("sara_r", "a long password", Phone), Cancel);

        Assert.Equal((HttpStatusCode.Conflict, "username_taken"), (taken.StatusCode, await ErrorCodeAsync(taken)));
        Assert.Equal((HttpStatusCode.BadRequest, "weak_password"), (weak.StatusCode, await ErrorCodeAsync(weak)));
        Assert.Equal((HttpStatusCode.BadRequest, "bad_phone"), (badPhone.StatusCode, await ErrorCodeAsync(badPhone)));
        Assert.Equal(HttpStatusCode.OK, full.StatusCode);
        var me = await MeAsync(browser);
        Assert.Equal("+989121234567", me.GetProperty("unverified_phone").GetString());
        Assert.False(me.GetProperty("phone_verified").GetBoolean());
    }

    [Fact]
    [Trait("Rule", "AUTH-51")]
    public async Task AUTH51_a_known_account_logs_in_with_the_code_alone()
    {
        await using var app = await StartAsync();
        await app.AddUserAsync(phone: "+989121234567");
        var browser = app.Browser();
        (await DalanApp.AskCodeAsync(browser, Phone)).EnsureSuccessStatusCode();

        var response = await browser.PostAsJsonAsync("/api/auth/sms/verify", new { phone = Phone, code = app.Sms.Sent[^1].Code }, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-52")]
    public async Task AUTH52_a_phone_with_no_code_is_kept_unproven_and_a_code_proves_it()
    {
        // Sign-up off, so the email login helper makes the account with the name alone.
        await using var app = await Http.StartAsync(postgres);
        var browser = await app.LoginByEmailAsync(Email);
        var smsBefore = app.Sms.Sent.Count;

        var kept = await browser.PostAsJsonAsync("/api/account/phone", new { phone = Phone }, Cancel);

        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        Assert.Equal(smsBefore, app.Sms.Sent.Count);
        var me = await MeAsync(browser);
        Assert.Equal("+989121234567", me.GetProperty("unverified_phone").GetString());
        Assert.False(me.GetProperty("phone_verified").GetBoolean());

        (await DalanApp.AskCodeAsync(browser, Phone)).EnsureSuccessStatusCode();
        (await browser.PostAsJsonAsync("/api/account/phone", new { phone = Phone, code = app.Sms.Sent[^1].Code }, Cancel)).EnsureSuccessStatusCode();

        me = await MeAsync(browser);
        Assert.True(me.GetProperty("phone_verified").GetBoolean());
        Assert.Equal(JsonValueKind.Null, me.GetProperty("unverified_phone").ValueKind);
    }
}
