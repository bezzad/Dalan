using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Traffic;

/// <summary>One visitor request as its site's owner sees it (SITE-27). The path has no query, so a secret in it stays out.</summary>
internal sealed record TrafficEntry(long Id, DateTimeOffset At, string Address, string Method, string Path, int Status, int Ms);

/// <summary>
/// SITE-27: the last requests of each site, in memory only, for "Inspect traffic" in the site guide (CLI-111). At most
/// <see cref="SitesOptions.TrafficRequests"/> per site; a restart or a deleted site forgets them. The legal record is
/// admin.access_log, not this.
/// </summary>
internal sealed class SiteTraffic(IOptionsMonitor<SitesOptions> options)
{
    private readonly ConcurrentDictionary<string, Queue<TrafficEntry>> sites = new(StringComparer.Ordinal);
    private long last;

    public void Add(string site, DateTimeOffset at, string address, string method, string path, int status, int ms)
    {
        var max = options.CurrentValue.TrafficRequests;
        if (max <= 0) return;
        var entry = new TrafficEntry(Interlocked.Increment(ref last), at, address, method, path, status, ms);
        var queue = sites.GetOrAdd(site, _ => new Queue<TrafficEntry>());
        lock (queue)
        {
            queue.Enqueue(entry);
            while (queue.Count > max) queue.Dequeue();
        }
    }

    /// <summary>The site's requests newer than <paramref name="after"/>, oldest first.</summary>
    public IReadOnlyList<TrafficEntry> After(string site, long after)
    {
        if (!sites.TryGetValue(site, out var queue)) return [];
        lock (queue) return [.. queue.Where(entry => entry.Id > after)];
    }

    public void Forget(string site) => sites.TryRemove(site, out _);
}
