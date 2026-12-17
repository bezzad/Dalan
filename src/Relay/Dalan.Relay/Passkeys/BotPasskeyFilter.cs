using System.Globalization;
using Dalan.Relay.ClientApi;
using Microsoft.AspNetCore.Http;

namespace Dalan.Relay.Passkeys;

/// <summary>REL-70: every call under /api/bots/{botId}/ of a locked bot needs this browser's passkey check.</summary>
internal sealed class BotPasskeyFilter(BotLocks locks) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        return http.Request.RouteValues["botId"] is { } value
            && long.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.None, CultureInfo.InvariantCulture, out var botId)
            && !locks.IsOpen(http, botId, ClientApiFilter.UserId(http))
                ? PasskeyRequired()
                : await next(context);
    }

    public static IResult PasskeyRequired() => ApiJson.Error(StatusCodes.Status403Forbidden, "passkey_required",
        "This bot opens only after your passkey. Confirm it on your console site.");
}
