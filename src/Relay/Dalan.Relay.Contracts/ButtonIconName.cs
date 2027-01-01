namespace Dalan.Relay.Contracts;

/// <summary>REL-77: the name of an uploaded picture. On a button any short text is a key (REL-84).</summary>
public static class ButtonIconName
{
    public static bool IsName(string name) =>
        name.Length is > 0 and <= 32 && name[0] is not ('-' or '_')
        && name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '-' or '_');
}
