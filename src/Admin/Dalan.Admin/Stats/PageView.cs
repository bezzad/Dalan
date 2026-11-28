namespace Dalan.Admin.Stats;

/// <summary>ADM-23: the views of one page on one day. Only the day, the path and a number: nothing about who looked.</summary>
public sealed class PageView
{
    public DateOnly Day { get; set; }
    public required string Path { get; set; }
    public int Views { get; set; }
}

/// <summary>ADM-24: how many addresses looked at the site on one day. Only the number is kept.</summary>
public sealed class SiteDay
{
    public DateOnly Day { get; set; }
    public int Visitors { get; set; }
}
