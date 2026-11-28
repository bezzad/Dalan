namespace Dalan.Sites.Contracts;

/// <summary>ADM-25: every site name and every demo ever made.</summary>
public sealed record SiteCounts(int Sites, int Demos);

/// <summary>ADM-25: sites and demos made per day. A day with none is left out.</summary>
public sealed record SitesPerDay(IReadOnlyDictionary<DateOnly, int> Sites, IReadOnlyDictionary<DateOnly, int> Demos);

/// <summary>What the admin door asks of Sites (ADM-19, ADM-25).</summary>
public interface ISiteAdmin
{
    /// <summary>Sites with a live agent session now.</summary>
    int CountOnline();

    Task<SiteCounts> CountAsync(CancellationToken cancellationToken);

    /// <summary>Made since <paramref name="since"/>, by their date in <paramref name="timeZone"/> (an IANA name); ended demos too.</summary>
    Task<SitesPerDay> CreatedPerDayAsync(DateTimeOffset since, string timeZone, CancellationToken cancellationToken);
}
