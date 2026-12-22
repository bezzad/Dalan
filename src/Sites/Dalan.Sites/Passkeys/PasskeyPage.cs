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

    /// <summary>SITE-61: the page that adds a new device with a QR and approves a computer (SITE-62).</summary>
    public const string Device = "device";

    /// <summary>SITE-65: the page of a bot's passkey check (REL-69).</summary>
    public const string Bot = "bot";

    /// <summary>SITE-65: the bot check page's script (bot.js, embedded).</summary>
    private static readonly string BotScript = Read("bot.js");

    /// <summary>The page's script (passkey.js, embedded): the browser tests run the same file.</summary>
    private static readonly string Script = Read("passkey.js");

    /// <summary>SITE-61, SITE-62: the device page's script (device.js, embedded): the browser tests run the same file.</summary>
    private static readonly string DeviceScript = Read("device.js");

    /// <param name="mark">This browser has the device mark (SITE-54): a failed login stays on the page.</param>
    /// <param name="passkeySite">The site is in mode passkey: the add page logs in with a passkey the browser already has (SITE-56).</param>
    /// <param name="canAdd">Dalan's login may add this device (SITE-39); false once the owner has a passkey or a lock (SITE-60).</param>
    public static string Render(string kind, string site, string nonce, bool fresh, bool mark = false, bool passkeySite = true, string? acceptLanguage = null,
        bool canAdd = true)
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
                "در ویندوز «Windows Hello» را انتخاب کنید. اگر این گزینه را نمی‌بینید، در Settings › Accounts › Sign-in options یک PIN بسازید یا پیوند جدیدی بگیرید و آن را در Edge باز کنید.",
                "On Windows pick \"Windows Hello\". Not there? Set a PIN in Settings > Accounts > Sign-in options first, or open a new link in Edge.",
                english)}</p>"""
            : "";
        // SITE-55: the login page offers account sign-in only after a failed passkey attempt.
        var second = register ? "" : canAdd
            ? $"""<a id="add" class="button second" href="/.dalan/passkey/add" hidden><span>{Paired("ورود با حساب دالان", "Log in with Dalan", english)}</span></a>"""
            : $"""<p id="newdevice" class="translation" hidden>{Paired(NewDeviceFa, NewDeviceEn, english)}</p>""";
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
            </style></head><body><main data-kind="{{{kind}}}" data-mark="{{{(mark ? "1" : "0")}}}" data-login="{{{(passkeySite ? "1" : "0")}}}" data-add="{{{(canAdd ? "1" : "0")}}}">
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

    /// <summary>SITE-55, SITE-60: what a browser with no passkey reads once Dalan's login may not add it.</summary>
    public const string NewDeviceFa = "از دستگاه جدید استفاده می‌کنید؟ سایت را روی دستگاهی که کلید عبورتان در آن ذخیره شده باز کنید. سپس در تنظیمات، «افزودن دستگاه» را انتخاب کنید.";
    public const string NewDeviceEn = "A new device? Open this site on a device that has your passkey, then Settings > Add a device.";

    /// <summary>
    /// SITE-61, SITE-62: the device page, for a browser logged in with the passkey: a QR of a new one-time link with the time left,
    /// "New code" and "Copy link", and a field for a computer's code. The QR comes from POST /.dalan/passkey/device.
    /// </summary>
    public static string RenderDevice(string site, string nonce, int minutes, string back, string? acceptLanguage = null)
    {
        var english = Proxy.SitePages.EnglishFirst(acceptLanguage);
        var (lang, direction) = english ? ("en", "ltr") : ("fa", "rtl");
        var (otherLang, otherDirection) = english ? ("fa", "rtl") : ("en", "ltr");
        string Pair(string fa, string en) => Paired(fa, en, english);
        string Two(string fa, string en) => $"""<p>{(english ? en : fa)}</p><p class="translation" lang="{otherLang}" dir="{otherDirection}">{(english ? fa : en)}</p>""";
        var n = minutes.ToString(System.Globalization.CultureInfo.InvariantCulture);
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
            h1{font-size:1.25rem;margin:0}h2{font-size:1.05rem;margin:0}p{margin:0;line-height:1.8}.translation{color:var(--muted);font-size:.92rem}
            #qr{background:#fff;border-radius:var(--radius-s);padding:var(--space-s);width:min(16rem,100%);justify-self:center}#qr svg{display:block;width:100%;height:auto}
            #left{font-variant-numeric:tabular-nums;direction:ltr}.row{display:flex;gap:var(--space-s);justify-content:center;flex-wrap:wrap}
            section{display:grid;gap:var(--space-s);border-top:1px solid var(--line);padding-top:var(--space-m)}
            input{font:inherit;font-size:1.25rem;letter-spacing:.3em;text-align:center;direction:ltr;min-width:0;padding:10px 12px;border-radius:var(--field-radius);border:1px solid var(--control-line);background:var(--surface);color:var(--text)}
            button,a.button{font:inherit;white-space:normal;padding-block:var(--space-s)}button:disabled{opacity:.6;cursor:wait}
            small{color:var(--muted);direction:ltr}
            #toast{position:fixed;inset-block-end:calc(var(--space-m) + env(safe-area-inset-bottom,0px));inset-inline-end:var(--space-m);max-width:min(24rem,calc(100vw - 2 * var(--space-m)));background:var(--surface);color:var(--text);border:1px solid var(--line);border-radius:var(--radius-s);box-shadow:var(--shadow);padding:var(--space-s) var(--space-m);display:flex;gap:var(--space-s);align-items:center;text-align:start;line-height:1.6}
            #toast::before{content:"";flex:none;width:8px;height:8px;border-radius:50%;background:var(--muted)}#toast[data-kind=ok]::before{background:var(--brand)}#toast[data-kind=error]::before{background:var(--danger)}
            .second{color:var(--text);text-decoration:none}
            </style></head><body><main data-kind="device" data-back="{{{WebUtility.HtmlEncode(back)}}}">
            <h1>{{{Pair("افزودن دستگاه جدید", "Add a device")}}}</h1>
            {{{Two($"این کد QR را با دوربین گوشی یا کامپیوتر جدید اسکن کنید یا پیوند را روی آن دستگاه باز کنید. پیوند یک‌بارمصرف است و {n} دقیقه اعتبار دارد.",
                $"Scan this QR with the camera of the new phone or computer, or open the link there. It works once, for {n} minutes.")}}}
            <div id="qr" role="img" aria-label="QR"></div>
            <p id="left" aria-live="polite"></p>
            <div class="row"><button id="copy" type="button" class="second"><span>{{{Pair("کپی پیوند", "Copy link")}}}</span></button>
            <button id="new" type="button" class="primary"><span>{{{Pair("کد جدید", "New code")}}}</span></button></div>
            <section><h2>{{{Pair("تأیید یک کامپیوتر", "Approve a computer")}}}</h2>
            {{{Two("کدی را که «dalan console setup» روی کامپیوتر نشان می‌دهد اینجا وارد کنید.", "Type the code that «dalan console setup» shows on the computer.")}}}
            <input id="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" aria-label="Code">
            <button id="approve" type="button" class="second"><span>{{{Pair("تأیید کامپیوتر", "Approve the computer")}}}</span></button></section>
            <a id="back" class="button second" href="/"><span>{{{Pair("بازگشت", "Back")}}}</span></a>
            <small dir="ltr">{{{WebUtility.HtmlEncode(site)}}} · Dalan</small>
            </main>
            <div id="toast" role="status" aria-live="polite" hidden></div>
            <script nonce="{{{nonce}}}">
            {{{DeviceScript}}}
            </script></body></html>
            """;
    }

    /// <summary>
    /// SITE-65: the page of a bot's passkey check. Its script posts the token; with no passkey session it goes to the passkey login and
    /// comes back here, then to Dalan with the one-time code.
    /// </summary>
    public static string RenderBot(string site, string nonce, string? acceptLanguage = null)
    {
        var english = Proxy.SitePages.EnglishFirst(acceptLanguage);
        var (lang, direction) = english ? ("en", "ltr") : ("fa", "rtl");
        var (otherLang, otherDirection) = english ? ("fa", "rtl") : ("en", "ltr");
        var (fa, en) = ("در حال تأیید بات با کلید عبور شما…", "Confirming the bot with your passkey…");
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
            #error{color:var(--danger);min-height:1.5em}small{color:var(--muted);direction:ltr}
            </style></head><body><main data-kind="bot">
            <h1>{{{Paired("تأیید بات", "Confirm the bot", english)}}}</h1>
            <p>{{{(english ? en : fa)}}}</p><p class="translation" lang="{{{otherLang}}}" dir="{{{otherDirection}}}">{{{(english ? fa : en)}}}</p>
            <p id="error" role="alert"></p>
            <small dir="ltr">{{{WebUtility.HtmlEncode(site)}}} · Dalan</small>
            </main>
            <script nonce="{{{nonce}}}">
            {{{BotScript}}}
            </script></body></html>
            """;
    }

    private static string Paired(string fa, string en, bool english) => english
        ? $"""{en} · <bdi lang="fa" dir="rtl">{fa}</bdi>"""
        : $"""{fa} · <bdi lang="en" dir="ltr">{en}</bdi>""";

    private static string Read(string file)
    {
        using var stream = typeof(PasskeyPage).Assembly.GetManifestResourceStream($"Dalan.Sites.Passkeys.{file}")
            ?? throw new InvalidOperationException($"{file} is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
