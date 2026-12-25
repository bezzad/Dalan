namespace Dalan.Admin.Showcase;

public enum ShowcaseKind
{
    Site,
    Game,
}

/// <summary>ADM-36: a site or game of the public showcase. Bots are not here: Relay owns them (ADM-39).</summary>
public sealed class ShowcaseItem
{
    public long Id { get; set; }
    public ShowcaseKind Kind { get; set; }

    /// <summary>ADM-38: a checked https address, once in the table. The server never opens it.</summary>
    public required string Address { get; set; }

    public required string NameFa { get; set; }
    public required string LineFa { get; set; }
    public required string AltFa { get; set; }
    public required string NameEn { get; set; }
    public required string LineEn { get; set; }
    public required string AltEn { get; set; }

    /// <summary>ADM-41: never empty, so an older program always has a picture to show.</summary>
    public required byte[] Picture { get; set; }

    /// <summary>From the picture's bytes, never from the upload's name or header.</summary>
    public required string PictureType { get; set; }

    /// <summary>ADM-41: the language of <see cref="Picture"/>, "fa" or "en"; null when it is for both.</summary>
    public string? PictureLang { get; set; }

    /// <summary>ADM-41: the English picture beside a Persian <see cref="Picture"/>.</summary>
    public byte[]? PictureEn { get; set; }

    public string? PictureEnType { get; set; }

    /// <summary>Part of the picture's public address, so a changed picture is never read from a cache.</summary>
    public int PictureVersion { get; set; }

    /// <summary>The place in its kind.</summary>
    public int Position { get; set; }
}
