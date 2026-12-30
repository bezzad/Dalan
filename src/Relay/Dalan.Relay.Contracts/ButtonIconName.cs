namespace Dalan.Relay.Contracts;

/// <summary>REL-77, REL-79: both APIs accept the same names, even before a builder uploads the picture.</summary>
public static class ButtonIconName
{
    public static bool Valid(string? name, bool only) => name is null ? !only : IsName(name);

    public static bool IsName(string name) =>
        name.Length is > 0 and <= 32 && name[0] is not ('-' or '_')
        && name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '-' or '_');
}
