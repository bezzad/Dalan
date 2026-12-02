namespace Dalan.Sites.Contracts;

/// <summary>ADM-25: every site name and every demo ever made.</summary>
public sealed record SiteCounts(int Sites, int Demos);

/// <summary>ADM-25: sites and demos made per day. A day with none is left out.</summary>
public sealed record SitesPerDay(IReadOnlyDictionary<DateOnly, int> Sites, IReadOnlyDictionary<DateOnly, int> Demos);

/// <summary>ADM-26: of the users asked about, who owns a site or demo, and whose agent ever opened one (SITE-28).</summary>
public sealed record SiteProgress(IReadOnlySet<long> Made, IReadOnlySet<long> Connected);

/// <summary>
/// ADM-30: the update tries of one agent version in one channel; ADM-31: halted is no longer offered; ADM-32: public is
/// offered to every agent, not only to beta users.
/// </summary>
public sealed record AgentUpdateStats(string Version, string Channel, int Tries, int Successes, bool Halted, bool Public);

/// <summary>What the admin door asks of Sites (ADM-19, ADM-25, ADM-30 to ADM-32).</summary>
public interface ISiteAdmin
{
    /// <summary>Sites with a live agent session now.</summary>
    int CountOnline();

    Task<SiteCounts> CountAsync(CancellationToken cancellationToken);

    /// <summary>Made since <paramref name="since"/>, by their date in <paramref name="timeZone"/> (an IANA name); ended demos too.</summary>
    Task<SitesPerDay> CreatedPerDayAsync(DateTimeOffset since, string timeZone, CancellationToken cancellationToken);

    /// <summary>ADM-26: how far these users got with sites. A demo is made by an agent, so it counts as connected too.</summary>
    Task<SiteProgress> ProgressAsync(IReadOnlyCollection<long> userIds, CancellationToken cancellationToken);

    /// <summary>ADM-30: newest version first.</summary>
    Task<IReadOnlyList<AgentUpdateStats>> AgentUpdatesAsync(CancellationToken cancellationToken);

    /// <summary>ADM-31: offers a halted version again; false when it was not halted.</summary>
    Task<bool> ResumeAgentVersionAsync(string version, CancellationToken cancellationToken);

    /// <summary>ADM-32: offers the version to everyone; false when it is not like 1.130.0.</summary>
    Task<bool> MakeAgentVersionPublicAsync(string version, CancellationToken cancellationToken);
}
