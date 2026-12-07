using Dalan.Relay.Bots;
using Dalan.Relay.Tests;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dalan.Telegram.Tests;

/// <summary>TG-27: the owner's own bot asks for a one-time passkey link, and the link goes only into the owner's chat.</summary>
public class PasskeyLinkTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static async Task<(DalanApp App, TelegramBot Bot, long BotId, long Owner)> OwnBotAsync(PostgresServer postgres, bool site = true)
    {
        var app = await RelayApp.StartAsync(postgres, ("Sites:Domain", "sites.test"), ("Sites:Scheme", "https"));
        var owner = await app.AddUserAsync("Bita", "bita");
        var (bot, token) = await app.Services.GetRequiredService<BotRegistry>().CreateAsync(owner, "vaultbot", "Vault bot", Cancel);
        if (site)
            await PostgresServer.ExecuteAsync(app.ConnectionString,
                $"INSERT INTO sites.sites (owner_user_id, name, created_at) VALUES ({owner}, 'vault', now())");
        return (app, new TelegramBot(app.CreateClient(), token), bot.Id, owner);
    }

    [Fact]
    [Trait("Rule", "TG-27")]
    public async Task TG27_the_link_goes_to_the_owners_chat_and_never_to_the_bot()
    {
        var (app, bot, botId, owner) = await OwnBotAsync(postgres);
        await using var _1 = app;
        await app.UserSaysAsync(botId, owner, "/passkey");

        var answer = await bot.PostJsonAsync("sendPasskeyLink", new { });

        answer.IsOk();
        Assert.True(answer.Result.GetBoolean());
        Assert.DoesNotContain("/.dalan/passkey/register#", answer.Body.GetRawText());
        var sent = (await app.MessagesAsync())[^1];
        Assert.Contains("https://vault.sites.test/.dalan/passkey/register#", sent.Content.Text);
        Assert.Equal(1L, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM sites.passkey_links"));
    }

    [Fact]
    [Trait("Rule", "TG-27")]
    public async Task TG27_no_chat_with_the_owner_or_no_site_fails()
    {
        var (app, bot, botId, owner) = await OwnBotAsync(postgres, site: false);
        await using var _1 = app;

        (await bot.PostJsonAsync("sendPasskeyLink", new { })).IsError(400, "Bad Request: no site");
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"INSERT INTO sites.sites (owner_user_id, name, created_at) VALUES ({owner}, 'vault', now())");
        (await bot.PostJsonAsync("sendPasskeyLink", new { site = "other" })).IsError(400, "Bad Request: site not found");
        (await bot.PostJsonAsync("sendPasskeyLink", new { })).IsError(403, "Forbidden: bot can't initiate conversation with a user");
        _ = botId;
    }

    [Fact]
    [Trait("Rule", "TG-27")]
    [Trait("Rule", "SITE-60")]
    public async Task TG27_an_owner_with_a_passkey_gets_no_link_from_a_bot()
    {
        var (app, bot, botId, owner) = await OwnBotAsync(postgres);
        await using var _1 = app;
        await app.UserSaysAsync(botId, owner, "/passkey");
        await PostgresServer.ExecuteAsync(app.ConnectionString, $"""
            INSERT INTO sites.passkeys (owner_user_id, credential_id, public_key, user_handle, sign_count, name, created_at)
            VALUES ({owner}, '\x01', '\x02', '\x03', 0, 'iPhone', now())
            """);
        var before = (await app.MessagesAsync()).Count;

        (await bot.PostJsonAsync("sendPasskeyLink", new { })).IsError(403, "Forbidden: passkey proof required");

        Assert.Equal(before, (await app.MessagesAsync()).Count);
        Assert.Equal(0L, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM sites.passkey_links"));
    }
}
