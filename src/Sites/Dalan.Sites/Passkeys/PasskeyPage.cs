using System.Net;

namespace Dalan.Sites.Passkeys;

/// <summary>
/// SITE-29 to SITE-31, SITE-55, SITE-56: Dalan's own passkey page on a site host, for login or to add a passkey. Both ask the browser at
/// once, with no tap where the browser allows it (as GitHub does); the button stays for a browser that needs a tap. The script is passkey.js. Persian first, then English;
/// everything inline, nothing from another host (CLAUDE.md rule 7). The script runs only with the nonce of its answer.
/// </summary>
internal static class PasskeyPage
{
    public const string Login = "login";
    public const string Register = "register";

    /// <summary>The page's script (passkey.js, embedded): the browser tests run the same file.</summary>
    private static readonly string Script = Read();

    /// <param name="mark">This browser has the device mark (SITE-54): a failed login stays on the page.</param>
    /// <param name="passkeySite">The site is in mode passkey: the add page logs in with a passkey the browser already has (SITE-56).</param>
    public static string Render(string kind, string site, string nonce, bool fresh, bool mark = false, bool passkeySite = true, string? acceptLanguage = null)
    {
        var register = kind == Register;
        var english = Proxy.SitePages.EnglishFirst(acceptLanguage);
        var (lang, direction) = english ? ("en", "ltr") : ("fa", "rtl");
        var (otherLang, otherDirection) = english ? ("fa", "rtl") : ("en", "ltr");
        var (titleFa, titleEn) = register
            ? ("افزودن کلید عبور برای این دستگاه", "Add a passkey for this device")
            : ("ورود با کلید عبور", "Log in with your passkey");
        var (noteFa, noteEn) = register
            ? ("با Face ID، Touch ID یا قفل دستگاه یک کلید عبور روی همین دستگاه بسازید. از این پس سایت‌های شما در دالان با همین کلید باز می‌شوند.",
                "Make a passkey on this device with Face ID, Touch ID or your device lock. From now on it opens your sites on Dalan.")
            : fresh
                ? ("این بخش حساس است؛ دوباره با کلید عبور تأیید کنید.", "This part is sensitive. Confirm with your passkey again.")
                : ("این سایت فقط برای صاحب آن است. با Face ID، Touch ID یا قفل دستگاه وارد شوید.",
                    "This site is only for its owner. Log in with Face ID, Touch ID or your device lock.");
        var button = register ? Paired("ساختن کلید عبور", "Make the passkey", english) : Paired("ورود", "Log in", english);
        var nameField = register
            ? $"""<label><span>{Paired("نام این دستگاه", "Name of this device", english)}</span><input id="name" maxlength="60" dir="auto" autocomplete="off"></label>"""
            : "";
        // SITE-59: on Windows, a failed try on the add page shows how to reach Windows Hello.
        var hint = register
            ? $"""<p id="hint" class="translation" hidden>{Paired(
                "روی ویندوز «Windows Hello» را انتخاب کنید. اگر نبود، اول در Settings › Accounts › Sign-in options یک PIN بسازید، یا یک پیوند تازه بگیرید و در Edge باز کنید.",
                "On Windows pick \"Windows Hello\". Not there? Set a PIN in Settings > Accounts > Sign-in options first, or open a new link in Edge.",
                english)}</p>"""
            : "";
        // SITE-55: the login page offers account sign-in only after a failed passkey attempt.
        var second = register ? "" : $"""<a id="add" class="button second" href="/.dalan/passkey/add" hidden><span>{Paired("ورود با حساب دالان", "Log in with Dalan", english)}</span></a>""";
        return $$$"""
            <!doctype html>
            <html lang="{{{lang}}}" dir="{{{direction}}}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <meta name="referrer" content="no-referrer"><title>Dalan · {{{WebUtility.HtmlEncode(site)}}}</title>
            <style nonce="{{{nonce}}}">
            {{{UiStyles.Tokens}}}
            {{{UiStyles.Controls}}}
            *{box-sizing:border-box}[hidden]{display:none!important}
            body{font-family:system-ui,-apple-system,"Segoe UI",Tahoma,sans-serif;background:var(--bg);color:var(--text);display:grid;place-items:center;min-height:100vh;margin:0;padding:var(--space-m)}
            main{background:var(--surface);border:1px solid var(--line);border-radius:var(--radius-m);padding:clamp(var(--space-m),5vw,var(--space-l));max-width:26rem;width:100%;display:grid;gap:var(--space-m);text-align:center;box-shadow:var(--shadow)}
            h1{font-size:1.25rem;margin:0}p{margin:0;line-height:1.8}.translation{color:var(--muted);font-size:.92rem}
            label{display:grid;gap:var(--field-gap);text-align:start;font-size:.92rem}
            input{font:inherit;font-size:1rem;min-width:0;padding:10px 12px;border-radius:var(--field-radius);border:1px solid var(--control-line);background:var(--surface);color:var(--text)}
            button,a.button{font:inherit;white-space:normal;padding-block:var(--space-s)}button:disabled{opacity:.6;cursor:wait}
            #error{color:var(--danger);min-height:1.5em}small{color:var(--muted);direction:ltr}
            .second{color:var(--text);text-decoration:none}
            </style></head><body><main data-kind="{{{kind}}}" data-mark="{{{(mark ? "1" : "0")}}}" data-login="{{{(passkeySite ? "1" : "0")}}}">
            <h1>{{{(english ? titleEn : titleFa)}}}<br><span class="translation" lang="{{{otherLang}}}" dir="{{{otherDirection}}}">{{{(english ? titleFa : titleEn)}}}</span></h1>
            <p>{{{(english ? noteEn : noteFa)}}}</p><p class="translation" lang="{{{otherLang}}}" dir="{{{otherDirection}}}">{{{(english ? noteFa : noteEn)}}}</p>
            {{{nameField}}}
            <button id="go" type="button" class="primary"><span>{{{button}}}</span></button>
            <p id="error" role="alert"></p>
            {{{hint}}}
            {{{second}}}
            <small dir="ltr">{{{WebUtility.HtmlEncode(site)}}} · Dalan</small>
            </main>
            <script nonce="{{{nonce}}}">
            {{{Script}}}
            </script></body></html>
            """;
    }

    private static string Paired(string fa, string en, bool english) => english
        ? $"""{en} · <bdi lang="fa" dir="rtl">{fa}</bdi>"""
        : $"""{fa} · <bdi lang="en" dir="ltr">{en}</bdi>""";

    private static string Read()
    {
        using var stream = typeof(PasskeyPage).Assembly.GetManifestResourceStream("Dalan.Sites.Passkeys.passkey.js")
            ?? throw new InvalidOperationException("passkey.js is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
