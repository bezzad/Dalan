using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.OAuth;

/// <summary>
/// AUTH-71: the provider's own limits, on top of the host's limit of every address (SEC-02): calls per minute of one address
/// on authorize, token, userinfo, revoke and logout (<c>Identity:OAuthCallsPerMinute</c>), and token calls per minute of one
/// client (<c>Identity:OAuthTokenCallsPerClient</c>), so a secret or a code cannot be guessed at from many addresses.
/// A new value applies to an address or client from its next window.
/// </summary>
internal sealed class OAuthLimits(IOptionsMonitor<IdentityOptions> options) : IDisposable
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(key =>
        RateLimitPartition.GetFixedWindowLimiter(key, name => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, name.StartsWith("client:", StringComparison.Ordinal)
                ? options.CurrentValue.OAuthTokenCallsPerClient
                : options.CurrentValue.OAuthCallsPerMinute),
            Window = Window,
            QueueLimit = 0,
        }));

    /// <summary>Null when the call may go on; else how long to wait.</summary>
    public TimeSpan? Check(string key)
    {
        using var lease = _limiter.AttemptAcquire(key);
        if (lease.IsAcquired) return null;
        return lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : Window;
    }

    /// <summary>429 with <c>Retry-After</c> in whole seconds, in the OAuth error shape.</summary>
    public static IResult TooMany(HttpContext http, TimeSpan wait)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds));
        http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        return Results.Json(new OAuthErrorJson("rate_limited", $"Too many calls. Wait {seconds} second(s) and try again."),
            AuthJson.Options, statusCode: StatusCodes.Status429TooManyRequests);
    }

    public void Dispose() => _limiter.Dispose();
}

/// <summary>AUTH-71: the per-address limit on every door of the provider, before any token, secret or session is read.</summary>
internal sealed class OAuthLimitFilter(OAuthLimits limits) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var address = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return limits.Check("ip:" + address) is { } wait ? OAuthLimits.TooMany(http, wait) : await next(context);
    }
}
