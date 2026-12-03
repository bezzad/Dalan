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
    public static string Render(string kind, string site, string nonce, bool fresh, bool mark = false, bool passkeySite = true)
    {
        var register = kind == Register;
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
        var button = register ? "ساختن کلید عبور · Make the passkey" : "ورود · Log in";
        var nameField = register
            ? """<label>نام این دستگاه · Name of this device<input id="name" maxlength="60" dir="auto" autocomplete="off"></label>"""
            : "";
        // SITE-55: the login page has no "Add this device"; only after a failed try does it offer Dalan's login.
        var second = register ? "" : """<a id="add" class="second" href="/.dalan/passkey/add" hidden>ورود با حساب دالان · Log in with Dalan</a>""";
        return $$$"""
            <!doctype html>
            <html lang="fa" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <meta name="referrer" content="no-referrer"><title>Dalan · {{{WebUtility.HtmlEncode(site)}}}</title>
            <style nonce="{{{nonce}}}">
            :root{color-scheme:light dark;--bg:#f6f7f9;--fg:#15181c;--card:#fff;--muted:#5d6670;--line:#dde1e6;--accent:#1f6feb;--bad:#c62828}
            @media (prefers-color-scheme:dark){:root{--bg:#0b0d10;--fg:#e6e8eb;--card:#14181d;--muted:#8a9099;--line:#262c33;--accent:#4c8dff;--bad:#ff6b6b}}
            *{box-sizing:border-box}[hidden]{display:none!important}body{font-family:system-ui,-apple-system,"Segoe UI",Tahoma,sans-serif;background:var(--bg);color:var(--fg);display:grid;place-items:center;min-height:100vh;margin:0;padding:16px}
            main{background:var(--card);border:1px solid var(--line);border-radius:16px;padding:24px;max-width:26rem;width:100%;display:grid;gap:14px;text-align:center}
            h1{font-size:1.25rem;margin:0}p{margin:0;line-height:1.8}.en{direction:ltr;color:var(--muted);font-size:.92rem}
            label{display:grid;gap:6px;text-align:start;font-size:.92rem}input{font:inherit;padding:10px 12px;border-radius:10px;border:1px solid var(--line);background:var(--bg);color:var(--fg)}
            button{font:inherit;font-weight:600;padding:12px;border:0;border-radius:12px;background:var(--accent);color:#fff;cursor:pointer}button:disabled{opacity:.6;cursor:wait}
            #error{color:var(--bad);min-height:1.5em}small{color:var(--muted);direction:ltr}
            .second{font:inherit;font-weight:600;padding:12px;border:1px solid var(--line);border-radius:12px;background:transparent;color:var(--accent);text-decoration:none}
            </style></head><body><main data-kind="{{{kind}}}" data-mark="{{{(mark ? "1" : "0")}}}" data-login="{{{(passkeySite ? "1" : "0")}}}">
            <h1>{{{titleFa}}}<br><span class="en">{{{titleEn}}}</span></h1>
            <p>{{{noteFa}}}</p><p class="en">{{{noteEn}}}</p>
            {{{nameField}}}
            <button id="go" type="button">{{{button}}}</button>
            <p id="error" role="alert"></p>
            {{{second}}}
            <small dir="ltr">{{{WebUtility.HtmlEncode(site)}}} · Dalan</small>
            </main>
            <script nonce="{{{nonce}}}">
            {{{Script}}}
            </script></body></html>
            """;
    }

    private static string Read()
    {
        using var stream = typeof(PasskeyPage).Assembly.GetManifestResourceStream("Dalan.Sites.Passkeys.passkey.js")
            ?? throw new InvalidOperationException("passkey.js is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
