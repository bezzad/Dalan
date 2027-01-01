using System.Text.Json;
using Dalan.Relay.Contracts;

namespace Dalan.Telegram;

/// <summary>TG-08 and TG-14: Telegram's reply_markup, turned into the keyboards of the core.</summary>
internal static class ReplyMarkup
{
    // Inline buttons that ask for something Dalan does not have (games, payments, web apps, logins).
    private static readonly string[] UnsupportedInlineFields =
    [
        "login_url", "web_app", "callback_game", "pay", "copy_text",
    ];

    /// <summary>
    /// Returns null when all is well, otherwise what is wrong.
    /// <paramref name="keyboard"/>: null = the message does not change the reply keyboard, no rows = remove it.
    /// <paramref name="inline"/>: the buttons under the message, or null.
    /// <paramref name="icons"/>: TG-32, Dalan's own field beside the keyboard: SVGs by a key, or null.
    /// </summary>
    public static string? Read(
        TelegramParameters parameters, out List<List<string>>? keyboard, out List<List<InlineButton>>? inline, out KeyboardOptions? options,
        out Dictionary<string, string>? icons)
    {
        icons = null;
        keyboard = null;
        inline = null;
        options = null;
        if (!parameters.TryObject("reply_markup", out var given)) return "can't parse reply markup: it must be a JSON object";
        if (given is not { } markup) return null;

        markup.TryGetProperty("icons", out var givenIcons);
        if (IconFields.ReadMap(givenIcons, out icons) is { } iconsProblem) return iconsProblem;
        if (markup.TryGetProperty("inline_keyboard", out var inlineRows)) return ReadInline(inlineRows, out inline);

        if (markup.TryGetProperty("remove_keyboard", out var remove) && remove.ValueKind == JsonValueKind.True)
        {
            keyboard = [];
            return null;
        }

        if (!markup.TryGetProperty("keyboard", out var rows))
            return "this kind of reply markup is not supported by Dalan; use inline_keyboard, keyboard or remove_keyboard";

        if (ReadRows<ReplyButton>(rows, ReplyButtonOf, out var buttons) is { } problem) return problem;

        keyboard = buttons!.ConvertAll(row => row.ConvertAll(b => b.Text));
        var styles = buttons.ConvertAll(row => row.ConvertAll(b => b.Style));
        options = new KeyboardOptions(
            Flag(markup, "is_persistent"), Flag(markup, "resize_keyboard"), Flag(markup, "one_time_keyboard"),
            styles.Exists(row => row.Exists(style => style is not null)) ? styles : null,
            buttons.ConvertAll(row => row.ConvertAll(b => b.Icon)), buttons.ConvertAll(row => row.ConvertAll(b => b.IconOnly)));
        return null;
    }

    private static bool Flag(JsonElement markup, string name) =>
        markup.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    /// <summary>For an edit: only inline buttons, or none.</summary>
    public static string? ReadInline(TelegramParameters parameters, out List<List<InlineButton>>? inline, out Dictionary<string, string>? icons)
    {
        if (Read(parameters, out var keyboard, out inline, out _, out icons) is { } problem) return problem;
        return keyboard is null ? null : "inline keyboard expected";
    }

    private static string? ReadInline(JsonElement rows, out List<List<InlineButton>>? inline) =>
        ReadRows(rows, InlineButtonOf, out inline);

    private static string? ReadRows<T>(JsonElement rows, ReadButton<T> read, out List<List<T>>? keyboard)
    {
        keyboard = null;
        if (rows.ValueKind != JsonValueKind.Array) return "can't parse reply markup: a keyboard must be a list of rows";

        var result = new List<List<T>>();
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array) return "can't parse reply markup: each keyboard row must be a list of buttons";

            var buttons = new List<T>();
            foreach (var button in row.EnumerateArray())
            {
                if (read(button, out var value) is { } problem) return problem;
                buttons.Add(value);
            }

            result.Add(buttons);
        }

        keyboard = result;
        return null;
    }

    private delegate string? ReadButton<T>(JsonElement button, out T value);

    private readonly record struct ReplyButton(string Text, string? Style, string? Icon = null, bool IconOnly = false);

    /// <summary>TG-31: Dalan's own fields; the core checks the icon itself.</summary>
    private static string? ReadIcon(JsonElement button, out string? icon, out bool only)
    {
        button.TryGetProperty("icon", out var given);
        button.TryGetProperty("icon_only", out var givenOnly);
        return IconFields.ReadButton(given, givenOnly, out icon, out only);
    }

    /// <summary>A reply button is a text, or an object with "text" and an optional "style". A tap sends that text.</summary>
    private static string? ReplyButtonOf(JsonElement button, out ReplyButton value)
    {
        value = new ReplyButton("", null);
        if (button.ValueKind == JsonValueKind.String)
        {
            value = new ReplyButton(button.GetString()!, null);
            return null;
        }

        if (TextOf(button) is not { } text) return "can't parse reply markup: a keyboard button must be a text or an object with text";

        // A button that asks the user for a contact, a place or a web app would wait for an answer Dalan cannot give.
        foreach (var field in button.EnumerateObject())
        {
            if (field.Name.StartsWith("request_", StringComparison.Ordinal) || field.Name == "web_app")
                return $"keyboard button field {field.Name} is not supported by Dalan";
        }

        // icon_custom_emoji_id only decorates the button; Dalan ignores it. A wrong style is refused by the core.
        if (ReadIcon(button, out var icon, out var only) is { } problem) return problem;
        value = new ReplyButton(text, StyleOf(button), icon, only);
        return null;
    }

    /// <summary>
    /// An inline button: text and callback_data, url or a switch query. The core checks the limits (REL-20).
    /// TG-14: Dalan has no inline mode and no other chats, so the three switch kinds all fill the input of this chat.
    /// </summary>
    private static string? InlineButtonOf(JsonElement button, out InlineButton value)
    {
        value = new InlineButton("");
        if (TextOf(button) is not { } text) return "can't parse inline keyboard button: it must be an object with text";

        foreach (var field in button.EnumerateObject())
        {
            if (UnsupportedInlineFields.Contains(field.Name)) return $"inline keyboard button field {field.Name} is not supported by Dalan";
        }

        var switchQuery = StringOf(button, "switch_inline_query_current_chat") ?? StringOf(button, "switch_inline_query");
        if (switchQuery is null && button.TryGetProperty("switch_inline_query_chosen_chat", out var chosen))
            switchQuery = chosen.ValueKind == JsonValueKind.Object ? StringOf(chosen, "query") ?? "" : "";

        if (ReadIcon(button, out var icon, out var only) is { } problem) return problem;
        value = new InlineButton(text, StringOf(button, "callback_data"), StringOf(button, "url"), StyleOf(button), switchQuery, icon, only);
        return null;
    }

    private static string? StyleOf(JsonElement button) => StringOf(button, "style");

    private static string? TextOf(JsonElement button) => StringOf(button, "text");

    private static string? StringOf(JsonElement button, string name) =>
        button.ValueKind == JsonValueKind.Object && button.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
