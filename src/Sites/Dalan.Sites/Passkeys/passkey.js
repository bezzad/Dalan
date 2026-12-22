// SITE-30, SITE-31, SITE-55, SITE-56, SITE-59: the script of Dalan's passkey page on a site host (PasskeyPage.cs inlines it with the
// answer's nonce). The page's <main> says what it is: data-kind "login" or "register", data-mark "1" when this browser has the
// device mark (SITE-54), data-login "1" when the site is in mode passkey, data-add "0" when Dalan's login may not add a device (the
// owner has a passkey or a console lock, SITE-60): then a failure shows the new-device line, never Dalan's login. The browser tests (tests/client-e2e/passkey.spec.ts)
// run this file as it is.
(() => {
  const main = document.querySelector("main");
  const kind = main.dataset.kind, mark = main.dataset.mark === "1", passkeySite = main.dataset.login === "1";
  const open = main.dataset.add !== "0";
  const token = kind === "register" ? location.hash.slice(1) : "";
  const back = new URLSearchParams(location.search).get("r") || "/";
  if (token) history.replaceState(null, "", location.pathname);
  const addUrl = "/.dalan/passkey/add?r=" + encodeURIComponent(back);
  const go = document.getElementById("go"), error = document.getElementById("error"), name = document.getElementById("name");
  const add = document.getElementById("add"), hint = document.getElementById("hint"), newDevice = document.getElementById("newdevice");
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
  const options = which => post("/.dalan/passkey/" + which + "/options", { token });
  function show(failure) {
    const code = failure && failure.error;
    if (code === "link_used_or_expired") say("این پیوند قبلاً استفاده شده یا مهلت آن تمام شده است. پیوند جدیدی درخواست کنید.", "This link was used or is too old. Get a new one.");
    else if (code === "too_many_attempts") say("تعداد تلاش‌ها از حد مجاز گذشت. یک دقیقه صبر کنید.", "Too many tries. Wait a minute.");
    // SITE-42: the password manager already holds a passkey of the owner's (excludeCredentials), on a site with no passkey login.
    else if (failure && failure.name === "InvalidStateError") say("کلید عبور شما قبلاً در این برنامه‌ی مدیریت رمز عبور ذخیره شده است. با همان کلید وارد شوید یا برنامه‌ی دیگری انتخاب کنید.", "This password manager already has a passkey of yours. Log in with it, or pick another password manager.");
    else if (failure && failure.name === "NotAllowedError") say("درخواست لغو شد یا مهلت آن تمام شد.", "Cancelled, or it took too long.");
    else say("درخواست انجام نشد. دوباره تلاش کنید.", "It did not work. Try again.");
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
  async function finish(which, body) {
    body.return = back;
    const done = await post("/.dalan/passkey/" + which, body);
    location.replace(done.next);
  }
  // SITE-55: log in with the passkey this browser already has. A browser with no mark that finds none goes on to Dalan's login.
  async function login(auto) {
    let publicKey;
    try {
      publicKey = await options("login");
    } catch (failure) {
      if (open && failure && failure.error === "no_passkey") return location.replace(addUrl);
      return failed(failure, auto);
    }
    try {
      await finish("login", await get(publicKey));
    } catch (failure) {
      if (open && !mark && failure && failure.name === "NotAllowedError") return location.replace(addUrl);
      failed(failure, auto);
    }
  }
  // SITE-56: make the passkey. When the password manager already has one of the owner's, log in with it instead.
  async function register(auto) {
    let publicKey;
    try {
      publicKey = await options("register");
      await finish("register", await create(publicKey));
    } catch (failure) {
      if (passkeySite && failure && failure.name === "InvalidStateError") {
        try {
          return await finish("login", await get(await options("login")));
        } catch (again) {
          return failed(again, auto);
        }
      }
      failed(failure, auto);
    }
  }
  function failed(failure, auto) {
    // A browser that wants a tap refuses the first, automatic try: that is not the owner's cancel.
    if (auto && failure && failure.name === "NotAllowedError") say("برای ادامه دکمه‌ی بالا را بزنید.", "Tap the button above to go on.");
    else show(failure);
    // SITE-59: Windows with no "Windows Hello" choice (no PIN), or Chrome that tries only Google Password Manager.
    if (hint && !auto && /Windows/.test(navigator.userAgent) && !(failure && failure.error)) hint.hidden = false;
    if (kind === "login") go.textContent = "دوباره · Try again";
    if (add && open) add.hidden = false;
    // SITE-60: a new device comes only from a device that has the passkey.
    if (newDevice && !open) newDevice.hidden = false;
    go.disabled = false;
  }
  go.addEventListener("click", () => {
    go.disabled = true;
    error.textContent = "";
    (kind === "register" ? register : login)(false);
  });
  // SITE-55, SITE-56: ask at once, as GitHub does; no tap where the browser allows it.
  go.disabled = true;
  (kind === "register" ? register : login)(true);
})();
