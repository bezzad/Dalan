using System.Net;
using System.Net.Http.Json;
using Dalan.Testing;

namespace Dalan.Admin.Tests;

public class SupportReplyTests(PostgresServer postgres)
{
    [Fact]
    [Trait("Rule", "SUP-04")]
    [Trait("Rule", "ADM-18")]
    public async Task Admin_reply_stays_in_history_and_delivery_can_retry()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        var user = DalanApp.From(await app.LoginByEmailAsync("owner@example.com"), "203.0.113.12:42000");
        using var submitted = await user.PostAsJsonAsync("/api/contact", new { subject = "Install", text = "Please help" }, AdminApp.Cancel);
        var id = (await submitted.JsonAsync()).GetProperty("id").GetInt64();
        var endpoint = $"/api/admin/support/{id}/replies";
        var requestId = Guid.NewGuid();

        app.Email.Fails = true;
        using var reply = await admin.PostAsJsonAsync(endpoint, new { text = "Please try again", request_id = requestId }, AdminApp.Cancel);
        reply.EnsureSuccessStatusCode();
        Assert.Equal(2, (await user.JsonAsync($"/api/support/{id}")).Rows("messages").Length);
        Assert.Empty(app.Email.SupportReplies);
        Assert.Equal($"/support/{id}", Assert.Single((await user.JsonAsync("/api/inbox")).Rows("notices")).GetProperty("link").GetString());
        Assert.Empty(app.Sms.Notices);

        app.Email.Fails = false;
        app.Time.Advance(TimeSpan.FromMinutes(2));
        using var retry = await admin.PostAsJsonAsync(endpoint, new { text = "Please try again", request_id = requestId }, AdminApp.Cancel);
        retry.EnsureSuccessStatusCode();
        await SupportGuestTests.WaitForMailAsync(() => app.Email.SupportReplies.Count > 0);
        var sent = Assert.Single(app.Email.SupportReplies);
        Assert.Equal("owner@example.com", sent.Email);
        Assert.EndsWith($"/support/{id}", sent.Link, StringComparison.Ordinal);
        Assert.Equal(2, (await user.JsonAsync($"/api/support/{id}")).Rows("messages").Length);
        Assert.Single((await user.JsonAsync("/api/inbox")).Rows("notices"));
    }

    [Fact]
    [Trait("Rule", "SUP-04")]
    public async Task A_guest_gets_a_reply_and_a_fresh_scoped_return_link()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        var visitor = DalanApp.From(app.Browser(), "203.0.113.14:42000");
        using var submitted = await SupportGuestTests.SendGuestAsync(app, visitor, "guest@example.com", "Please help");
        var id = (await submitted.JsonAsync()).GetProperty("id").GetInt64();
        using var reply = await admin.PostAsJsonAsync($"/api/admin/support/{id}/replies",
            new { text = "Here is the fix", request_id = Guid.NewGuid() }, AdminApp.Cancel);
        reply.EnsureSuccessStatusCode();
        Assert.Equal("Here is the fix", Assert.Single(app.Email.SupportReplies).Text);
        var newBrowser = app.Browser();
        var fragment = new Uri(app.Email.SupportReplies[0].Link).Fragment;
        using var proof = await newBrowser.PostAsJsonAsync("/api/support/guest/verify",
            new { token = fragment["#token=".Length..] }, AdminApp.Cancel);
        proof.EnsureSuccessStatusCode();
        Assert.Equal(2, (await newBrowser.JsonAsync($"/api/support/guest/{id}")).Rows("messages").Length);
        Assert.Equal(HttpStatusCode.NotFound, (await newBrowser.GetAsync($"/api/support/guest/{id + 1}", AdminApp.Cancel)).StatusCode);
        Assert.Empty(app.Sms.Notices);
    }
    [Fact]
    [Trait("Rule", "SUP-04")]
    public async Task An_old_guest_receives_no_reply_text_until_the_address_is_verified()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        await PostgresServer.ExecuteAsync(app.ConnectionString, """
            INSERT INTO admin.contact_messages (id, email, text, address, at, read)
            VALUES (42, 'guest@example.com', 'Legacy body', '203.0.113.9', now(), false)
            """);
        using var reply = await admin.PostAsJsonAsync("/api/admin/support/42/replies",
            new { text = "Private answer", request_id = Guid.NewGuid() }, AdminApp.Cancel);
        reply.EnsureSuccessStatusCode();

        Assert.Empty(app.Email.SupportReplies);
        var proofUrl = new Uri(Assert.Single(app.Email.Links).Link);
        var visitor = app.Browser();
        using var proof = await visitor.PostAsJsonAsync("/api/support/guest/verify",
            new { token = proofUrl.Fragment["#token=".Length..] }, AdminApp.Cancel);
        proof.EnsureSuccessStatusCode();

        Assert.Equal("Private answer", Assert.Single(app.Email.SupportReplies).Text);
        Assert.Equal(2, (await visitor.JsonAsync("/api/support/guest/42")).Rows("messages").Length);
    }
}
