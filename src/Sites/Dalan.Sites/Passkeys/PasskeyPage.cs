using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Dalan.Sites.Passkeys;

/// <summary>
/// SITE-29 to SITE-31, SITE-55, SITE-56: Dalan's own passkey page on a site host, for login or to add a passkey. Both ask the browser at
/// once, with no tap where the browser allows it (as GitHub does); the button stays for a browser that needs a tap. The script is
/// passkey.js. Each page is in one language (SITE-75): its words are in texts.json, and an answer holds only its own language.
/// Everything is inline, nothing from another host (CLAUDE.md rule 7). The script runs only with the nonce of its answer.
/// </summary>
internal static class PasskeyPage
{
    public const string Login = "login";
    public const string Register = "register";

    /// <summary>SITE-61: the page that adds a new device with a QR and approves a computer (SITE-62).</summary>
    public const string Device = "device";

    /// <summary>SITE-65: the page of a bot's passkey check (REL-69).</summary>
    public const string Bot = "bot";

    // The scripts, the style and the words (embedded): the browser tests use the same files.
    private static readonly string LanguageScript = Read("language.js");
    private static readonly string BotScript = Read("bot.js");
    private static readonly string Script = Read("passkey.js");
    private static readonly string DeviceScript = Read("device.js");

    /// <summary>Language ("en", "fa"), then "page" (HTML), "script" (every script) or one script's name, then key and text.</summary>
    private static readonly Dictionary<string, Dictionary<string, Dictionary<string, string>>> Texts =
        JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Dictionary<string, string>>>>(Read("texts.json"))!;

    private static readonly string Style = Read("page.css");

    /// <param name="mark">This browser has the device mark (SITE-54): a failed login stays on the page.</param>
    /// <param name="passkeySite">The site is in mode passkey: the add page logs in with a passkey the browser already has (SITE-56).</param>
    /// <param name="canAdd">Dalan's login may add this device (SITE-39); false once the owner has a passkey or a lock (SITE-60).</param>
    public static string Render(string kind, string site, string nonce, bool fresh, bool english, bool mark = false, bool passkeySite = true, bool canAdd = true)
    {
        var texts = Texts[english ? "en" : "fa"]["page"];
        var register = kind == Register;
        var note = register ? "register.note" : fresh ? "login.fresh" : "login.note";
        var name = register
            ? $"""<label><span data-t="register.name">{texts["register.name"]}</span><input id="name" maxlength="60" dir="auto" autocomplete="off"></label>"""
            : "";
        // SITE-59: on Windows, a failed try on the add page shows how to reach Windows Hello.
        // SITE-55: the login page offers account sign-in, or the new-device line (SITE-60), only after a failed passkey attempt.
        var after = register ? $"""<p id="hint" class="quiet" data-t="register.hint" hidden>{texts["register.hint"]}</p>"""
            : canAdd ? $"""<a id="add" class="button second" href="/.dalan/passkey/add" hidden><span data-t="login.add">{texts["login.add"]}</span></a>"""
            : $"""<p id="newdevice" class="quiet" data-t="login.newdevice" hidden>{texts["login.newdevice"]}</p>""";
        return Page(site, nonce, english, "passkey", Script,
            $"""data-kind="{kind}" data-mark="{(mark ? "1" : "0")}" data-login="{(passkeySite ? "1" : "0")}" data-add="{(canAdd ? "1" : "0")}" """.TrimEnd(),
            $"""
            <h1 data-t="{kind}.title">{texts[kind + ".title"]}</h1>
            <p data-t="{note}">{texts[note]}</p>
            {name}
            <button id="go" type="button" class="primary"><span data-t="{kind}.go">{texts[kind + ".go"]}</span></button>
            <p id="error" role="alert"></p>
            {after}
            """);
    }

    /// <summary>
    /// SITE-61, SITE-62: the device page, for a browser logged in with the passkey: a QR of a new one-time link with the time left,
    /// "New code" and "Copy link", and a field for a computer's code. The QR comes from POST /.dalan/passkey/device.
    /// </summary>
    public static string RenderDevice(string site, string nonce, int minutes, string back, bool english)
    {
        var texts = Texts[english ? "en" : "fa"]["page"];
        var note = texts["device.note"].Replace("{minutes}", Digits(minutes, english), StringComparison.Ordinal);
        return Page(site, nonce, english, "device", DeviceScript, $"""data-kind="device" data-back="{WebUtility.HtmlEncode(back)}" """.TrimEnd(),
            $"""
            <h1 data-t="device.title">{texts["device.title"]}</h1>
            <p data-t="device.note">{note}</p>
            <div id="qr" role="img" data-label="device.qr" aria-label="{texts["device.qr"]}"></div>
            <p id="left" aria-live="polite"></p>
            <div class="row"><button id="copy" type="button" class="second"><span data-t="device.copy">{texts["device.copy"]}</span></button>
            <button id="new" type="button" class="primary"><span data-t="device.new">{texts["device.new"]}</span></button></div>
            <section><h2 data-t="device.approve.title">{texts["device.approve.title"]}</h2>
            <p data-t="device.approve.note">{texts["device.approve.note"]}</p>
            <input id="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" data-label="device.code" aria-label="{texts["device.code"]}">
            <button id="approve" type="button" class="second"><span data-t="device.approve">{texts["device.approve"]}</span></button></section>
            <a id="back" class="button second" href="/"><span data-t="device.back">{texts["device.back"]}</span></a>
            """,
            """<div id="toast" role="status" aria-live="polite" hidden></div>""");
    }

    /// <summary>
    /// SITE-65: the page of a bot's passkey check. Its script posts the token; with no passkey session it goes to the passkey login and
    /// comes back here, then to Dalan with the one-time code.
    /// </summary>
    public static string RenderBot(string site, string nonce, bool english)
    {
        var texts = Texts[english ? "en" : "fa"]["page"];
        return Page(site, nonce, english, "bot", BotScript, "data-kind=\"bot\"",
            $"""
            <h1 data-t="bot.title">{texts["bot.title"]}</h1>
            <p data-t="bot.note">{texts["bot.note"]}</p>
            <p id="error" role="alert"></p>
            """);
    }

    /// <summary>The frame of the pages: the head, the language button (SITE-76) in the corner, the card, and the scripts with their words.</summary>
    /// <param name="own">The name of the script's own words in texts.json.</param>
    /// <param name="card">HTML with its texts already encoded.</param>
    private static string Page(string site, string nonce, bool english, string own, string script, string main, string card, string end = "")
    {
        var (lang, direction) = english ? ("en", "ltr") : ("fa", "rtl");
        var texts = Texts[lang];
        var page = texts["page"];
        var host = WebUtility.HtmlEncode(site);
        // Serialized with "<" escaped, so no text can end the block.
        var words = JsonSerializer.Serialize(texts["script"].Concat(texts[own]).ToDictionary(text => text.Key, text => text.Value));
        return $$$"""
            <!doctype html>
            <html lang="{{{lang}}}" dir="{{{direction}}}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <meta name="referrer" content="no-referrer"><title>{{{page["brand"]}}} · {{{host}}}</title>
            <style nonce="{{{nonce}}}">
            {{{UiStyles.Tokens}}}
            {{{UiStyles.Controls}}}
            {{{Style}}}
            </style></head><body>
            <button id="language" type="button" class="round" data-label="language" title="{{{page["language"]}}}" aria-label="{{{page["language"]}}}"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3a9 9 0 1 0 0 18a9 9 0 0 0 0-18z"/><path d="M3 12h18"/><path d="M12 3c3 3 3 15 0 18"/><path d="M12 3c-3 3-3 15 0 18"/></svg></button>
            <main {{{main}}}>
            {{{card}}}
            <small><bdi dir="ltr">{{{host}}}</bdi> · <span data-t="brand">{{{page["brand"]}}}</span></small>
            </main>
            {{{end}}}
            <script id="texts" type="application/json">{{{words}}}</script>
            <script nonce="{{{nonce}}}">
            {{{LanguageScript}}}
            {{{script}}}
            </script></body></html>
            """;
    }

    /// <summary>A number in the page's digits.</summary>
    private static string Digits(int number, bool english)
    {
        var text = number.ToString(CultureInfo.InvariantCulture);
        return english ? text : string.Concat(text.Select(digit => char.IsAsciiDigit(digit) ? (char)('۰' + (digit - '0')) : digit));
    }

    private static string Read(string file)
    {
        using var stream = typeof(PasskeyPage).Assembly.GetManifestResourceStream($"Dalan.Sites.Passkeys.{file}")
            ?? throw new InvalidOperationException($"{file} is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
