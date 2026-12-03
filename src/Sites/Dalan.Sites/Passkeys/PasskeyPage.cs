using System.Net;

namespace Dalan.Sites.Passkeys;

/// <summary>
/// SITE-29 to SITE-31, SITE-55, SITE-56: Dalan's own passkey page on a site host, for login or to add a passkey. Both ask the browser at
/// once, with no tap where the browser allows it (as GitHub does); the button stays for a browser that needs a tap. Persian first, then English;
/// everything inline, nothing from another host (CLAUDE.md rule 7). The script runs only with the nonce of its answer.
/// </summary>
internal static class PasskeyPage
{
    public const string Login = "login";
    public const string Register = "register";

    /// <param name="passkeySite">The site is in mode passkey: the add page also offers a passkey of another device (SITE-56).</param>
    public static string Render(string kind, string site, string nonce, bool fresh, bool passkeySite = true)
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
        // SITE-56: on the add page, a passkey the owner already has on another device (a phone over QR, another password manager).
        // SITE-55: the login page has no "Add this device"; only after a failed try does it offer Dalan's login.
        var second = register
            ? passkeySite ? """<button id="other" class="second" type="button">کلید عبور روی دستگاه دیگری دارم · I have a passkey on another device</button>""" : ""
            : """<a id="add" class="second" href="/.dalan/passkey/add" hidden>ورود با حساب دالان · Log in with Dalan</a>""";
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
            </style></head><body><main>
            <h1>{{{titleFa}}}<br><span class="en">{{{titleEn}}}</span></h1>
            <p>{{{noteFa}}}</p><p class="en">{{{noteEn}}}</p>
            {{{nameField}}}
            <button id="go" type="button">{{{button}}}</button>
            <p id="error" role="alert"></p>
            {{{second}}}
            <small dir="ltr">{{{WebUtility.HtmlEncode(site)}}} · Dalan</small>
            </main>
            <script nonce="{{{nonce}}}">
            (() => {
              const kind = "{{{kind}}}";
              const token = kind === "register" ? location.hash.slice(1) : "";
              const back = new URLSearchParams(location.search).get("r") || "/";
              if (token) history.replaceState(null, "", location.pathname);
              const addUrl = "/.dalan/passkey/add?r=" + encodeURIComponent(back);
              const go = document.getElementById("go"), error = document.getElementById("error"), name = document.getElementById("name");
              const add = document.getElementById("add"), other = document.getElementById("other");
              if (add) add.href = addUrl;
              if (name) name.value = /iPhone/.test(navigator.userAgent) ? "iPhone" : /iPad/.test(navigator.userAgent) ? "iPad"
                : /Mac/.test(navigator.userAgent) ? "Mac" : /Android/.test(navigator.userAgent) ? "Android"
                : /Windows/.test(navigator.userAgent) ? "Windows" : "";
              const bytes = text => Uint8Array.from(atob(text.replace(/-/g, "+").replace(/_/g, "/") + "===".slice((text.length + 3) % 4)), c => c.charCodeAt(0));
              const text = buffer => btoa(String.fromCharCode(...new Uint8Array(buffer))).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
              const say = (fa, en) => { error.textContent = fa + " · " + en; };
              async function post(path, body) {
                const answer = await fetch(path, { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
                const json = await answer.json().catch(() => ({}));
                if (!answer.ok) throw json;
                return json;
              }
              // Safari before iOS 17.4 asks for the passkey only inside a tap, so the options are fetched before it.
              let options = null;
              async function prepare() {
                try {
                  options = await post("/.dalan/passkey/" + kind + "/options", { token });
                  go.disabled = false;
                  return true;
                } catch (failure) {
                  options = null;
                  // SITE-55: the owner has no passkey left; this browser goes through Dalan's login to add one.
                  if (kind === "login" && failure && failure.error === "no_passkey") location.replace(addUrl);
                  else show(failure);
                  return false;
                }
              }
              function show(failure) {
                const code = failure && failure.error;
                if (code === "link_used_or_expired") say("این پیوند استفاده شده یا منقضی شده است. پیوند تازه بگیرید.", "This link was used or is too old. Get a new one.");
                else if (code === "too_many_attempts") say("تلاش‌ها زیاد بود. یک دقیقه صبر کنید.", "Too many tries. Wait a minute.");
                else if (code === "no_passkey") say("هنوز کلید عبوری ندارید. همین‌جا یکی بسازید.", "You have no passkey yet. Make one here.");
                // SITE-42: the password manager already holds a passkey of the owner's (excludeCredentials).
                else if (failure && failure.name === "InvalidStateError") say("این مدیر رمز از قبل یک کلید عبور شما را دارد. با همان وارد شوید، یا مدیر رمز دیگری انتخاب کنید.", "This password manager already has a passkey of yours. Log in with it, or pick another password manager.");
                else if (failure && failure.name === "NotAllowedError") say("لغو شد یا زمان آن گذشت.", "Cancelled, or it took too long.");
                else say("نشد. دوباره تلاش کنید.", "It did not work. Try again.");
              }
              async function create(publicKey) {
                publicKey.challenge = bytes(publicKey.challenge);
                publicKey.user.id = bytes(publicKey.user.id);
                (publicKey.excludeCredentials || []).forEach(c => { c.id = bytes(c.id); });
                const credential = await navigator.credentials.create({ publicKey });
                return { token, name: name.value, credential: { id: credential.id, rawId: text(credential.rawId), type: credential.type,
                  clientExtensionResults: credential.getClientExtensionResults(),
                  response: { attestationObject: text(credential.response.attestationObject), clientDataJSON: text(credential.response.clientDataJSON),
                    transports: credential.response.getTransports ? credential.response.getTransports() : [] } } };
              }
              async function get(publicKey) {
                publicKey.challenge = bytes(publicKey.challenge);
                (publicKey.allowCredentials || []).forEach(c => { c.id = bytes(c.id); });
                const credential = await navigator.credentials.get({ publicKey });
                const r = credential.response;
                return { credential: { id: credential.id, rawId: text(credential.rawId), type: credential.type,
                  clientExtensionResults: credential.getClientExtensionResults(),
                  response: { authenticatorData: text(r.authenticatorData), clientDataJSON: text(r.clientDataJSON), signature: text(r.signature),
                    userHandle: r.userHandle ? text(r.userHandle) : null } } };
              }
              async function run(which, publicKey, auto) {
                go.disabled = true;
                if (other) other.disabled = true;
                error.textContent = "";
                try {
                  const body = which === "register" ? await create(publicKey) : await get(publicKey);
                  body.return = back;
                  const done = await post("/.dalan/passkey/" + which, body);
                  location.replace(done.next);
                } catch (failure) {
                  // A browser that wants a tap refuses the first, automatic try: that is not the owner's cancel.
                  if (auto && failure && failure.name === "NotAllowedError") say("برای ادامه دکمه‌ی بالا را بزنید.", "Tap the button above to go on.");
                  else show(failure);
                  if (kind === "login") go.textContent = "دوباره · Try again";
                  if (add) add.hidden = false;
                  if (other) other.disabled = false;
                  prepare();
                }
              }
              go.disabled = true;
              go.addEventListener("click", () => {
                if (!options) return prepare();
                const publicKey = options;
                options = null;
                run(kind, publicKey, false);
              });
              // SITE-56: log in with a passkey the owner already has; the add page's own options are fetched again after it.
              if (other) other.addEventListener("click", async () => {
                other.disabled = true;
                go.disabled = true;
                options = null;
                try {
                  run("login", await post("/.dalan/passkey/login/options", {}), false);
                } catch (failure) {
                  show(failure);
                  other.disabled = false;
                  prepare();
                }
              });
              // SITE-55, SITE-56: ask at once, as GitHub does; no tap where the browser allows it.
              prepare().then(ready => {
                if (!ready || !options) return;
                const publicKey = options;
                options = null;
                run(kind, publicKey, true);
              });
            })();
            </script></body></html>
            """;
    }
}
