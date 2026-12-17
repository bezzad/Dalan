using Dalan.Relay.Builder;
using Dalan.Relay.ClientApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Dalan.Relay.Passkeys;

/// <summary>
/// REL-69 to REL-72: a bot's Login with Passkey. In the Client API group, so only a session calls (never an access key), with the
/// access log and the per-user limit; outside the lock of REL-70, so a locked bot can be opened.
/// </summary>
internal static class BotPasskeyEndpoints
{
    public static void MapBotPasskeys(this RouteGroupBuilder api)
    {
        api.MapPost("/bots/{botId:long}/passkey/check", async (long botId, HttpContext http, BotPasskeys passkeys) =>
            await passkeys.CheckAsync(ClientApiFilter.UserId(http), botId, (await ApiJson.ReadAsync<PasskeyCheckRequest>(http))?.For, http.RequestAborted));
        api.MapPost("/bots/{botId:long}/passkey/unlock", async (long botId, HttpContext http, BotPasskeys passkeys) =>
            await passkeys.UnlockAsync(http, ClientApiFilter.UserId(http), botId, (await ApiJson.ReadAsync<PasskeyCodeRequest>(http))?.Code));
        api.MapPut("/bots/{botId:long}/passkey", async (long botId, HttpContext http, BotPasskeys passkeys, BuilderBots bots) =>
        {
            var userId = ClientApiFilter.UserId(http);
            var (error, codes) = await passkeys.SetAsync(userId, botId, await ApiJson.ReadAsync<PasskeySwitchRequest>(http), http.RequestAborted);
            if (error is not null) return error;
            var bot = await bots.GetAsync(userId, botId, http.RequestAborted);
            return Results.Json(new PasskeySwitchJson(bot.Body, codes), ApiJson.Options, statusCode: bot.Status);
        });
    }
}
