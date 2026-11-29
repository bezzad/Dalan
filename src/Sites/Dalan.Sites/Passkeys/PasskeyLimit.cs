using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Passkeys;

/// <summary>
/// SITE-34: at most <see cref="SitesOptions.PasskeyCallsPerMinute"/> passkey calls per visitor address in each minute. In memory:
/// one process (docs/ARCHITECTURE.md), and a restart only gives a stranger one more minute.
/// </summary>
internal sealed class PasskeyLimit(IOptionsMonitor<SitesOptions> options, TimeProvider time)
{
    private readonly ConcurrentDictionary<string, (long Minute, int Calls)> _calls = new(StringComparer.Ordinal);
    private long _swept;

    public bool TryEnter(IPAddress? address)
    {
        var minute = time.GetUtcNow().ToUnixTimeSeconds() / 60;
        if (Interlocked.Exchange(ref _swept, minute) != minute)
            foreach (var (old, value) in _calls)
                if (value.Minute != minute) _calls.TryRemove(old, out _);

        var key = address is null ? "" : (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
        var now = _calls.AddOrUpdate(key, (minute, 1), (_, old) => old.Minute == minute ? (minute, old.Calls + 1) : (minute, 1));
        return now.Calls <= options.CurrentValue.PasskeyCallsPerMinute;
    }
}
