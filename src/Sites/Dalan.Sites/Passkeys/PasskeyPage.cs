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

    /// <summary>The page's script (passkey.js, embedded): the browser tests run the same file.</summary>
    private static readonly string Script = Read();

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
                "روی ویندوز «Windows Hello» را انتخاب کنید. اگر نبود، اول در Settings › Accounts › Sign-in options یک PIN بسازید، یا یک پیوند تازه بگیرید و در Edge باز کنید.",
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
    public const string NewDeviceFa = "دستگاه تازه؟ این سایت را روی دستگاهی که کلید عبور شما را دارد باز کنید، بعد تنظیمات › افزودن دستگاه.";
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
            #error{color:var(--danger);min-height:1.5em}#done{color:var(--success,var(--text))}small{color:var(--muted);direction:ltr}
            .second{color:var(--text);text-decoration:none}
            </style></head><body><main data-kind="device" data-back="{{{WebUtility.HtmlEncode(back)}}}">
            <h1>{{{Pair("افزودن دستگاه تازه", "Add a device")}}}</h1>
            {{{Two($"این QR را با دوربین گوشی یا کامپیوتر تازه بخوانید، یا پیوند را روی آن باز کنید. فقط یک بار و تا {n} دقیقه کار می‌کند.",
                $"Scan this QR with the camera of the new phone or computer, or open the link there. It works once, for {n} minutes.")}}}
            <div id="qr" role="img" aria-label="QR"></div>
            <p id="left" aria-live="polite"></p>
            <div class="row"><button id="copy" type="button" class="second"><span>{{{Pair("کپی پیوند", "Copy link")}}}</span></button>
            <button id="new" type="button" class="primary"><span>{{{Pair("کد تازه", "New code")}}}</span></button></div>
            <section><h2>{{{Pair("تأیید یک کامپیوتر", "Approve a computer")}}}</h2>
            {{{Two("کدی را که «dalan console setup» روی کامپیوتر نشان می‌دهد اینجا بزنید.", "Type the code that "dalan console setup" shows on the computer.")}}}
            <input id="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" aria-label="Code">
            <button id="approve" type="button" class="second"><span>{{{Pair("تأیید کامپیوتر", "Approve the computer")}}}</span></button></section>
            <p id="error" role="alert"></p><p id="done" role="status"></p>
            <a id="back" class="button second" href="/"><span>{{{Pair("بازگشت", "Back")}}}</span></a>
            <small dir="ltr">{{{WebUtility.HtmlEncode(site)}}} · Dalan</small>
            </main>
            <script nonce="{{{nonce}}}">
            {{{DeviceScript}}}
            </script></body></html>
            """;
    }

    /// <summary>SITE-61, SITE-62: the device page's script: a QR on load and on "New code", the time left, copy, approve.</summary>
    private const string DeviceScript = """
        (() => {
          const main = document.querySelector("main"), qr = document.getElementById("qr"), left = document.getElementById("left");
          const copy = document.getElementById("copy"), again = document.getElementById("new"), error = document.getElementById("error");
          const done = document.getElementById("done"), code = document.getElementById("code"), approve = document.getElementById("approve");
          const back = main.dataset.back || "/";
          document.getElementById("back").href = back.startsWith("/") && !back.startsWith("//") ? back : "/";
          let url = "", end = 0, timer = 0;
          const say = (fa, en) => { error.textContent = fa + " · " + en; };
          async function post(path, body) {
            const answer = await fetch(path, { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
            const json = await answer.json().catch(() => ({}));
            if (!answer.ok) throw json;
            return json;
          }
          function tick() {
            const ms = end - Date.now();
            if (ms <= 0) {
              clearInterval(timer); qr.hidden = true; copy.hidden = true;
              left.textContent = "وقت تمام شد · Time is up";
              return;
            }
            const s = Math.ceil(ms / 1000);
            left.textContent = Math.floor(s / 60) + ":" + String(s % 60).padStart(2, "0");
          }
          async function fresh() {
            again.disabled = true; error.textContent = "";
            try {
              const made = await post("/.dalan/passkey/device", {});
              url = made.url; end = Date.parse(made.expires_at);
              qr.innerHTML = made.svg; qr.hidden = false; copy.hidden = false;
              clearInterval(timer); timer = setInterval(tick, 1000); tick();
            } catch (failure) {
              if (failure && failure.error === "passkey_required") return location.replace("/.dalan/passkey?r=" + encodeURIComponent(location.pathname));
              if (failure && failure.error === "too_many_attempts") say("تلاش‌ها زیاد بود. یک دقیقه صبر کنید.", "Too many tries. Wait a minute.");
              else say("نشد. دوباره تلاش کنید.", "It did not work. Try again.");
            } finally { again.disabled = false; }
          }
          copy.addEventListener("click", async () => {
            try { await navigator.clipboard.writeText(url); done.textContent = "کپی شد · Copied"; } catch { say("کپی نشد.", "Could not copy."); }
          });
          again.addEventListener("click", fresh);
          approve.addEventListener("click", async () => {
            approve.disabled = true; error.textContent = ""; done.textContent = "";
            try {
              const ok = await post("/.dalan/passkey/approve", { code: code.value.trim() });
              done.textContent = "کامپیوتر «" + ok.site + "» تأیید شد · The computer of "" + ok.site + "" is approved";
              code.value = "";
            } catch (failure) {
              if (failure && failure.error === "code_not_found") say("این کد پیدا نشد یا وقتش گذشته است.", "This code was not found, or it is too old.");
              else if (failure && failure.error === "too_many_attempts") say("تلاش‌ها زیاد بود. یک دقیقه صبر کنید.", "Too many tries. Wait a minute.");
              else say("نشد. دوباره تلاش کنید.", "It did not work. Try again.");
            } finally { approve.disabled = false; }
          });
          fresh();
        })();
        """;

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
