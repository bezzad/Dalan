using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Dalan.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace Dalan.Admin.Tests;

public class SupportGuestTests(PostgresServer postgres)
{
    [Fact]
    [Trait("Rule", "SUP-02")]
    [Trait("Rule", "ADM-34")]
    public async Task Guest_confirms_one_topic_and_can_reply_without_an_account()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        var visitor = DalanApp.From(app.Browser(), "203.0.113.45:42000");
        var firstChallenge = await ChallengeAsync(app, visitor);
        using var submitted = await SendAsync(visitor, firstChallenge);
        Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);
        var id = (await submitted.JsonAsync()).GetProperty("id").GetInt64();
        Assert.Empty((await admin.JsonAsync("/api/admin/contact")).Rows());
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/support/guest/{id}", AdminApp.Cancel)).StatusCode);

        var link = Assert.Single(app.Email.Links).Link;
        var token = new Uri(link).Fragment["#token=".Length..];
        using var proved = await visitor.PostAsJsonAsync("/api/support/guest/verify", new { token }, AdminApp.Cancel);
        proved.EnsureSuccessStatusCode();
        Assert.Equal(id, (await proved.JsonAsync()).GetProperty("id").GetInt64());
        Assert.Single((await admin.JsonAsync("/api/admin/contact")).Rows());
        Assert.Single((await admin.JsonAsync("/api/inbox")).Rows("notices"));

        using var replayed = await visitor.PostAsJsonAsync("/api/support/guest/verify", new { token }, AdminApp.Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, replayed.StatusCode);
        Assert.Single((await admin.JsonAsync("/api/inbox")).Rows("notices"));

        using var appended = await visitor.PostAsJsonAsync($"/api/support/guest/{id}/replies", new { text = "More detail" }, AdminApp.Cancel);
        appended.EnsureSuccessStatusCode();
        Assert.Equal(2, (await visitor.JsonAsync($"/api/support/guest/{id}")).Rows("messages").Length);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Browser().GetAsync($"/api/support/guest/{id}", AdminApp.Cancel)).StatusCode);

        using var challengeReplay = await SendAsync(visitor, firstChallenge);
        Assert.Equal(HttpStatusCode.BadRequest, challengeReplay.StatusCode);
        Assert.Single(app.Email.Links);
    }

    [Fact]
    [Trait("Rule", "SUP-02")]
    public async Task Challenge_media_is_same_origin_expires_and_is_rate_limited()
    {
        await using var app = await AdminApp.StartAsync(postgres, ("Admin:SupportChallengePerAddressPerDay", "1"));
        var visitor = DalanApp.From(app.Browser(), "203.0.113.46:42000");
        var challenge = await ChallengeAsync(app, visitor);
        using var image = await visitor.GetAsync($"/api/support/challenge/{challenge.Id}/image", AdminApp.Cancel);
        using var audio = await visitor.GetAsync($"/api/support/challenge/{challenge.Id}/audio", AdminApp.Cancel);
        Assert.Equal("image/bmp", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal("audio/wav", audio.Content.Headers.ContentType?.MediaType);
        Assert.True(image.Headers.CacheControl?.NoStore);

        app.Time.Advance(TimeSpan.FromMinutes(3));
        using var expired = await SendAsync(visitor, challenge);
        Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
        using var limited = await visitor.PostAsJsonAsync("/api/support/challenge", new { }, AdminApp.Cancel);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Empty(app.Email.Links);
    }

    [Fact]
    [Trait("Rule", "SUP-02")]
    public async Task Unavailable_email_keeps_the_guest_message_pending_until_resend()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        var visitor = DalanApp.From(app.Browser(), "203.0.113.47:42000");
        app.Email.Fails = true;
        using var submitted = await SendAsync(visitor, await ChallengeAsync(app, visitor));
        var id = (await submitted.JsonAsync()).GetProperty("id").GetInt64();
        Assert.Empty((await admin.JsonAsync("/api/admin/contact")).Rows());
        Assert.Empty(app.Email.Links);

        app.Email.Fails = false;
        var challenge = await ChallengeAsync(app, visitor);
        using var resent = await visitor.PostAsJsonAsync("/api/support/guest/resend",
            new { id, email = "guest@example.com", challenge_id = challenge.Id, challenge_answer = challenge.Answer }, AdminApp.Cancel);
        Assert.Equal(HttpStatusCode.Accepted, resent.StatusCode);
        await WaitForMailAsync(() => app.Email.Links.Count > 0);
        Assert.Single(app.Email.Links);
    }

    internal static async Task WaitForMailAsync(Func<bool> delivered)
    {
        var wait = Stopwatch.StartNew();
        while (!delivered() && wait.Elapsed < TimeSpan.FromSeconds(5))
            await Task.Delay(20, AdminApp.Cancel);
    }

    internal static async Task<(Guid Id, string Answer)> ChallengeAsync(DalanApp app, HttpClient visitor)
    {
        using var response = await visitor.PostAsJsonAsync("/api/support/challenge", new { }, AdminApp.Cancel);
        var id = (await response.JsonAsync()).GetProperty("id").GetGuid();
        var protectedAnswer = await PostgresServer.ScalarAsync<string>(app.ConnectionString,
            $"SELECT protected_answer FROM admin.support_challenges WHERE id = '{id:D}'");
        var protector = app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("Dalan.Support.Challenge");
        return (id, protector.Unprotect(protectedAnswer));
    }

    internal static async Task<HttpResponseMessage> SendGuestAsync(
        DalanApp app, HttpClient visitor, string email, string text)
    {
        var challenge = await ChallengeAsync(app, visitor);
        var response = await visitor.PostAsJsonAsync("/api/contact",
            new { email, text, challenge_id = challenge.Id, challenge_answer = challenge.Answer }, AdminApp.Cancel);
        if (!response.IsSuccessStatusCode) return response;
        var link = new Uri(app.Email.Links[^1].Link);
        using var proof = await visitor.PostAsJsonAsync("/api/support/guest/verify",
            new { token = link.Fragment["#token=".Length..] }, AdminApp.Cancel);
        proof.EnsureSuccessStatusCode();
        return response;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient visitor, (Guid Id, string Answer) challenge) =>
        visitor.PostAsJsonAsync("/api/contact",
            new { email = "guest@example.com", subject = "Install", text = "Please help", challenge_id = challenge.Id,
                challenge_answer = challenge.Answer }, AdminApp.Cancel);
}
