using System.Globalization;
using System.Text;
using Dalan.Relay.Contracts;

namespace Dalan.Relay.Chats;

/// <summary>REL-82: one SVG of a message. The buttons have its key.</summary>
public sealed class MessageIcon
{
    public string Key { get; set; } = "";
    public string Svg { get; set; } = "";
}

/// <summary>
/// REL-79 and REL-82 to REL-85: the icons of the buttons of one message. On a button the text of an SVG starts with "&lt;"; any other text is
/// a key of the "icons" of the same call, or of none: then the button shows its text. Nobody here looks at the drawing (SEC-20 does).
/// </summary>
internal static class MessageIcons
{
    /// <summary>The form of a key, no limit to tune (design of m406, section 2). A longer text with no SVG is always a mistake, like an address.</summary>
    private const int MaxKeyLength = 64;

    /// <summary>
    /// The "icons" of a call as the other methods take them: no spaces around an SVG. Once for each call, because a hundred buttons may
    /// name one entry and a body may hold megabytes of spaces.
    /// </summary>
    public static Dictionary<string, string>? Trimmed(IReadOnlyDictionary<string, string>? icons) =>
        icons?.ToDictionary(icon => icon.Key, icon => Trim(icon.Value), StringComparer.Ordinal);

    /// <summary>Checks the icons the buttons of one call use. The keyboards have the right shape already.</summary>
    public static ChatError Check(
        KeyboardOptions? reply, List<List<InlineButton>>? inline, IReadOnlyDictionary<string, string>? icons, RelayOptions limits)
    {
        var used = (reply?.Icons ?? []).SelectMany((row, i) => row.Select((icon, j) => (Icon: icon, Only: reply!.IconOnly?[i][j] ?? false)))
            .Concat((inline ?? []).SelectMany(row => row.Select(button => (button.Icon, Only: button.IconOnly))));
        var total = 0L;
        var counted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (given, only) in used)
        {
            if (given is null)
            {
                if (only) return ChatError.BadIcon;
                continue;
            }

            var (name, svg) = Resolve(given, icons);
            if (!IsValid(name) || (svg is not null && !IsValid(svg))) return ChatError.BadIcon;
            if (svg is null || !counted.Add(svg)) continue;

            var bytes = Encoding.UTF8.GetByteCount(svg);
            if (bytes > limits.MaxIconSvgKb * 1024L) return ChatError.IconTooBig;
            total += bytes;
        }

        return total > limits.MaxMessageIconsKb * 1024L ? ChatError.IconsTooBig : ChatError.None;
    }

    /// <summary>
    /// Gives each different SVG behind the buttons one key, puts the keys on the buttons and the SVGs in <see cref="MessageContent.Icons"/>.
    /// The reply keyboard comes first, so it keeps its keys in an edit (REL-85). The keyboards must be new objects.
    /// </summary>
    public static void Keep(
        MessageContent content, IReadOnlyDictionary<string, string>? replyIcons, IReadOnlyDictionary<string, string>? inlineIcons)
    {
        var uses = new List<(string Name, string? Svg, Action<string> Write)>();
        void Use(string icon, IReadOnlyDictionary<string, string>? icons, Action<string> write)
        {
            var (name, svg) = Resolve(icon, icons);
            uses.Add((name, svg, write));
        }

        foreach (var icons in (content.ReplyKeyboard?.Rows ?? []).Select(row => row.Icons).OfType<List<string?>>())
        {
            for (var i = 0; i < icons.Count; i++)
            {
                var at = i;
                if (icons[at] is { } icon) Use(icon, replyIcons, key => icons[at] = key);
            }
        }

        foreach (var button in (content.InlineKeyboard?.Rows ?? []).SelectMany(row => row.Buttons))
            if (button.Icon is { } icon) Use(icon, inlineIcons, key => button.Icon = key);

        // A name with no SVG is taken too, so no key ever gives it a picture (REL-84).
        var taken = uses.Where(use => use.Svg is null).Select(use => use.Name).ToHashSet(StringComparer.Ordinal);
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, svg, _) in uses)
            if (svg is not null && !IsSvg(name) && !keys.ContainsKey(svg) && taken.Add(name)) keys.Add(svg, name);

        var next = 1;
        foreach (var (name, svg, write) in uses)
        {
            var key = name;
            if (svg is not null && !keys.TryGetValue(svg, out key))
            {
                do key = next++.ToString(CultureInfo.InvariantCulture);
                while (!taken.Add(key));
                keys.Add(svg, key);
            }

            write(key!);
        }

        content.Icons = keys.Count == 0 ? null : [.. keys.Select(pair => new MessageIcon { Key = pair.Value, Svg = pair.Key })];
    }

    /// <summary>REL-85: the buttons with what they show in place of a key, to compare two keyboards.</summary>
    public static List<List<InlineButton>>? Drawn(InlineKeyboard? keyboard, IReadOnlyDictionary<string, string>? icons) =>
        keyboard?.ToRows().ConvertAll(row => row.ConvertAll(button =>
        {
            if (button.Icon is not { } icon) return button;
            var (name, svg) = Resolve(icon, icons);
            return button with { Icon = svg ?? name };
        }));

    /// <summary>What an icon field means: its text without the spaces and byte order mark around it, and the SVG behind it, or null when there is none.</summary>
    private static (string Name, string? Svg) Resolve(string icon, IReadOnlyDictionary<string, string>? icons)
    {
        var name = Trim(icon);
        return (name, IsSvg(name) ? name : icons is not null && icons.TryGetValue(name, out var svg) ? svg : null);
    }

    private static bool IsSvg(string text) => text.StartsWith('<');

    /// <summary>PostgreSQL cannot keep a NUL character in jsonb.</summary>
    private static bool IsValid(string text) => text.Length > 0 && !text.Contains('\0') && (IsSvg(text) || text.Length <= MaxKeyLength);

    private static string Trim(string text)
    {
        static bool IsBlank(char c) => char.IsWhiteSpace(c) || c == '\uFEFF';
        var start = 0;
        var end = text.Length;
        while (start < end && IsBlank(text[start])) start++;
        while (end > start && IsBlank(text[end - 1])) end--;
        return text[start..end];
    }
}
