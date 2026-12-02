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

    /// <summary>
    /// SITE-27, SITE-45: one page of the site's requests: newer than <paramref name="after"/> and older than
    /// <paramref name="before"/>, at most <paramref name="limit"/> of the newest of those, oldest first; and whether an
    /// older kept request is left for the next page.
    /// </summary>
    public (IReadOnlyList<TrafficEntry> Requests, bool Older) Page(string site, long after, long? before, int limit)
    {
        if (!sites.TryGetValue(site, out var queue)) return ([], false);
        lock (queue)
        {
            var matching = queue.Where(entry => entry.Id > after && (before is null || entry.Id < before)).ToList();
            var page = matching.Skip(Math.Max(0, matching.Count - limit)).ToList();
            var older = page.Count > 0 && queue.Peek().Id < page[0].Id;
            return (page, older);
        }
    }

    public void Forget(string site) => sites.TryRemove(site, out _);
}
