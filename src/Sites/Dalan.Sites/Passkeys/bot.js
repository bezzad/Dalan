// SITE-65: the script of a bot's passkey check on the owner's console site (PasskeyPage.RenderBot inlines it with the answer's
// nonce). The token comes after "#" and is kept in this tab while the passkey login runs; the answer sends the browser back to
// Dalan with the one-time code. Its words come from texts.json through language.js (SITE-75).
(() => {
  const key = "dalan.botCheck";
  const error = document.getElementById("error");
  let token = location.hash.slice(1);
  if (token) {
    sessionStorage.setItem(key, token);
    history.replaceState(null, "", location.pathname);
  } else token = sessionStorage.getItem(key) || "";
  const say = key => passkeyPage.say(error, key);
  if (!token) return say("checkUsed");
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
      if (json.error === "too_many_attempts") return say("tooMany");
      sessionStorage.removeItem(key);
      say("checkUsed");
    }, () => say("failed"));
})();
