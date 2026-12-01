using Dalan.Relay.Live;
using Dalan.Relay.Tests;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dalan.Telegram.Tests;

/// <summary>TG-28: sendChatAction reaches the user as a chat action (REL-62).</summary>
public class ChatActionTests(PostgresServer postgres)
{
    private static async Task<ChatActed> NextActionAsync(IMessageSubscription subscription)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        while (true)
        {
            if (await subscription.Events.ReadAsync(limit.Token) is ChatActed acted) return acted;
        }
    }

    [Theory]
    [Trait("Rule", "TG-28")]
    [InlineData("typing", "typing")]
    [InlineData("upload_photo", "upload_photo")]
    [InlineData("upload_video_note", "upload_video")]
    [InlineData("record_video_note", "record_video")]
    [InlineData("choose_sticker", "typing")]
    [InlineData("find_location", "typing")]
    public async Task TG28_action_reaches_the_user(string sent, string shown)
    {
        var (app, bot, botId, _) = await TelegramBot.StartAsync(postgres);
        await using var _1 = app;
        var userId = await app.AddUserAsync();
        await app.UserSaysAsync(botId, userId, "/start");
        using var subscription = app.Services.GetRequiredService<IMessageNotifier>().Subscribe(userId);

        var answer = await bot.GetAsync("sendChatAction", $"chat_id={userId}&action={sent}");

        answer.IsOk();
        Assert.True(answer.Result.GetBoolean());
        var acted = await NextActionAsync(subscription);
        Assert.Equal(botId, acted.BotId);
        Assert.Equal(shown, acted.Action);
    }

    [Fact]
    [Trait("Rule", "TG-28")]
    public async Task TG28_wrong_action_is_telegrams_400()
    {
        var (app, bot, botId, _) = await TelegramBot.StartAsync(postgres);
        await using var _1 = app;
        var userId = await app.AddUserAsync();
        await app.UserSaysAsync(botId, userId, "/start");

        var answer = await bot.GetAsync("sendChatAction", $"chat_id={userId}&action=dancing");

        answer.IsError(400, "Bad Request: wrong parameter action in request");
    }

    [Fact]
    [Trait("Rule", "TG-28")]
    public async Task TG28_user_who_never_started_the_bot_gets_the_send_error()
    {
        var (app, bot, _, _) = await TelegramBot.StartAsync(postgres);
        await using var _1 = app;
        var userId = await app.AddUserAsync();

        var answer = await bot.GetAsync("sendChatAction", $"chat_id={userId}&action=typing");

        answer.IsError(403, "Forbidden: bot can't initiate conversation with a user");
    }
}
