// SITE-65: the script of a bot's passkey check on the owner's console site (PasskeyPage.RenderBot inlines it with the answer's
// nonce). The token comes after "#" and is kept in this tab while the passkey login runs; the answer sends the browser back to
// Dalan with the one-time code. Persian first, then English.
(() => {
  const key = "dalan.botCheck";
  const error = document.getElementById("error");
  let token = location.hash.slice(1);
  if (token) {
    sessionStorage.setItem(key, token);
    history.replaceState(null, "", location.pathname);
  } else token = sessionStorage.getItem(key) || "";
  const say = (fa, en) => { error.textContent = fa + " · " + en; };
  if (!token) return say("این درخواست تأیید قبلاً استفاده شده یا مهلت آن تمام شده است. در دالان دوباره اقدام کنید.", "This check was used or is too old. Start it again in Dalan.");
  const login = fresh => location.replace("/.dalan/passkey?r=" + encodeURIComponent("/.dalan/passkey/bot") + (fresh ? "&fresh=1" : ""));
  fetch("/.dalan/passkey/bot", { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ token }) })
    .then(async answer => {
      const json = await answer.json().catch(() => ({}));
      if (answer.ok && typeof json.url === "string") {
        sessionStorage.removeItem(key);
        return location.replace(json.url);
      }
      if (json.error === "passkey_required") return login(false);
      if (json.error === "fresh_passkey_required") return login(true);
      if (json.error === "too_many_attempts") return say("تعداد تلاش‌ها از حد مجاز گذشت. یک دقیقه صبر کنید.", "Too many tries. Wait a minute.");
      sessionStorage.removeItem(key);
      say("این درخواست تأیید قبلاً استفاده شده یا مهلت آن تمام شده است. در دالان دوباره اقدام کنید.", "This check was used or is too old. Start it again in Dalan.");
    }, () => say("درخواست انجام نشد. دوباره تلاش کنید.", "It did not work. Try again."));
})();
