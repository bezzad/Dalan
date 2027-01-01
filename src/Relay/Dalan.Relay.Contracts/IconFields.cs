using System.Text.Json;

namespace Dalan.Relay.Contracts;

/// <summary>REL-79, REL-82: reads Dalan's own icon fields of a call, the same way for both bot APIs. A method returns null when the types are right, otherwise what is wrong.</summary>
public static class IconFields
{
    /// <summary>The icon of one button, as given: the core checks it (REL-79, REL-83, REL-84).</summary>
    public static string? ReadButton(JsonElement icon, JsonElement iconOnly, out string? text, out bool only)
    {
        text = null;
        only = iconOnly.ValueKind == JsonValueKind.True;
        if (iconOnly.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.True or JsonValueKind.False))
            return "'icon_only' must be true or false";
        if (icon.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return null;
        if (icon.ValueKind != JsonValueKind.String) return "'icon' must be a text: the SVG itself, or a key of 'icons'";

        text = TextOf(icon);
        return null;
    }

    /// <summary>The field "icons": keys to SVG texts.</summary>
    public static string? ReadMap(JsonElement given, out Dictionary<string, string>? icons)
    {
        icons = null;
        if (given.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return null;

        const string Problem = "'icons' must be a JSON object of keys to SVG texts, like {\"refresh\": \"<svg ...>\"}";
        if (given.ValueKind != JsonValueKind.Object) return Problem;

        icons = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in given.EnumerateObject())
        {
            if (entry.Value.ValueKind != JsonValueKind.String) return Problem;
            if (KeyOf(entry) is { } key) icons[key] = TextOf(entry.Value);
        }

        return null;
    }

    /// <summary>Half of a surrogate pair is no text, and JSON can hold it. Empty then: the core refuses an empty icon on a button (REL-79).</summary>
    private static string TextOf(JsonElement value)
    {
        try
        {
            return value.GetString()!;
        }
        catch (InvalidOperationException)
        {
            return "";
        }
    }

    /// <summary>Null for a key with half of a surrogate pair: no button can name it.</summary>
    private static string? KeyOf(JsonProperty entry)
    {
        try
        {
            return entry.Name;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
