namespace Dalan.Relay.Contracts;

/// <summary>A checked picture: its bytes, and the type they say.</summary>
public sealed record ShowcasePicture(byte[] Bytes, string Type);

/// <summary>ADM-41, ADM-42: new bytes, or the name of a picture that is there ("both", "fa" or "en").</summary>
public sealed record PictureSource(byte[]? Data, string? Keep);

/// <summary>ADM-41, ADM-42: every picture the admin wants from now on; one that is not named here is gone.</summary>
public sealed record PicturesChange(PictureSource? Both, PictureSource? Fa, PictureSource? En);

/// <summary>ADM-41, REL-73: what a language shows: the address of a picture on this server and its text.</summary>
public sealed record ShownPicture(string Picture, string Alt);

/// <summary>ADM-41, ADM-42: one picture for both languages, or one for each, of which one may be missing.</summary>
public sealed record ShowcasePictures(ShowcasePicture? Both, ShowcasePicture? Fa, ShowcasePicture? En)
{
    public const string ForBoth = "both";
    public const string ForFa = "fa";
    public const string ForEn = "en";

    public static readonly ShowcasePictures None = new(null, null, null);

    public bool IsEmpty => this == None;

    /// <summary>These pictures after a change. Null when a new one is no picture or over a limit, one to keep is not there, or both ways are mixed.</summary>
    public ShowcasePictures? After(PicturesChange change, int maxKb, int maxSide)
    {
        if (change.Both is not null && (change.Fa ?? change.En) is not null) return null;
        var after = new ShowcasePictures(Take(change.Both), Take(change.Fa), Take(change.En));
        return (after.Both is null) == (change.Both is null) && (after.Fa is null) == (change.Fa is null) && (after.En is null) == (change.En is null)
            ? after
            : null;

        ShowcasePicture? Take(PictureSource? source) => source switch
        {
            { Data: { } data, Keep: null } => Pictures.TypeWithin(data, maxKb, maxSide) is { } type ? new ShowcasePicture(data, type) : null,
            { Data: null, Keep: ForBoth } => Both,
            { Data: null, Keep: ForFa } => Fa,
            { Data: null, Keep: ForEn } => En,
            _ => null,
        };
    }

    /// <summary>The names of the present pictures.</summary>
    public static IReadOnlyList<string> Present(bool both, bool fa, bool en)
    {
        (string Name, bool Here)[] all = [(ForBoth, both), (ForFa, fa), (ForEn, en)];
        return [.. all.Where(picture => picture.Here).Select(picture => picture.Name)];
    }

    /// <summary>The picture a language shows: its own, else the other one.</summary>
    public static string NameFor(string lang, IReadOnlyList<string> present) => present.Contains(lang) ? lang : present[0];

    /// <summary>The query of a picture's address: a new version for each change, so a cache never shows the old one.</summary>
    public static string Query(string lang, IReadOnlyList<string> present, int version) =>
        NameFor(lang, present) is var name && name == ForBoth ? $"?v={version}" : $"?v={version}&lang={name}";
}
