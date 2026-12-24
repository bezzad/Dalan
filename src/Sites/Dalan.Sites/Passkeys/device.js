// SITE-61, SITE-62: the device page: a QR of a one-time link on load and by the button for another one (drawn by this server, rule 7),
// the time left, the button that copies the link, and the field that approves a computer. Every action ends in a toast. Its words come from texts.json
// through language.js (passkeyPage, SITE-75).
(() => {
  const main = document.querySelector("main"), qr = document.getElementById("qr"), left = document.getElementById("left");
  const copy = document.getElementById("copy"), again = document.getElementById("new"), toastBox = document.getElementById("toast");
  const code = document.getElementById("code"), approve = document.getElementById("approve");
  const back = main.dataset.back || "/";
  document.getElementById("back").href = back.startsWith("/") && !back.startsWith("//") ? back : "/";
  let links = {}, end = 0, timer = 0, hide = 0;

  function toast(key, kind, values) {
    clearTimeout(hide);
    passkeyPage.say(toastBox, key, values);
    toastBox.dataset.kind = kind;
    toastBox.hidden = false;
    hide = setTimeout(() => { toastBox.hidden = true; }, kind === "error" ? 7000 : 4000);
  }
  toastBox.addEventListener("click", () => { toastBox.hidden = true; });

  async function post(path, body) {
    const answer = await fetch(path, { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
    const json = await answer.json().catch(() => ({}));
    if (!answer.ok) throw json;
    return json;
  }
  const failed = failure => failure && failure.error === "too_many_attempts" ? "tooMany" : "failed";

  function tick() {
    const ms = end - Date.now();
    if (ms <= 0) {
      clearInterval(timer); qr.hidden = true; copy.hidden = true;
      passkeyPage.say(left, "expired");
      return;
    }
    const s = Math.ceil(ms / 1000);
    passkeyPage.plain(left, passkeyPage.number(Math.floor(s / 60)) + ":" + passkeyPage.number(s % 60, 2));
  }

  function draw(svg) {
    // The server's own SVG (PasskeyLinks.Svg); parsed as SVG, so nothing in it runs.
    const picture = new DOMParser().parseFromString(svg, "image/svg+xml").documentElement;
    if (picture.nodeName.toLowerCase() !== "svg") throw new Error("not an svg");
    qr.replaceChildren(document.importNode(picture, true));
  }

  /** SITE-76: the same one-time link in the language of the page, for the QR and for copying. */
  function show() {
    const link = links[passkeyPage.lang()];
    if (!link) return;
    draw(link.svg);
    if (end > Date.now()) tick();
  }
  passkeyPage.onChange(show);
  passkeyPage.onFailure(() => toast("failed", "error"));

  async function fresh(byHand) {
    again.disabled = true;
    try {
      const made = await post("/.dalan/passkey/device", {});
      links = made.links; end = Date.parse(made.expires_at);
      show(); qr.hidden = false; copy.hidden = false;
      clearInterval(timer); timer = setInterval(tick, 1000); tick();
      if (byHand) toast("made", "ok");
    } catch (failure) {
      if (failure && failure.error === "passkey_required") return location.replace("/.dalan/passkey?r=" + encodeURIComponent(location.pathname));
      toast(failed(failure), "error");
    } finally { again.disabled = false; }
  }

  copy.addEventListener("click", async () => {
    try { await navigator.clipboard.writeText(links[passkeyPage.lang()].url); toast("copied", "ok"); }
    catch { toast("copyFailed", "error"); }
  });
  again.addEventListener("click", () => fresh(true));

  async function send() {
    const typed = code.value.trim();
    if (!/^[0-9]{6}$/.test(typed)) { toast("sixDigits", "error"); code.focus(); return; }
    approve.disabled = true;
    try {
      const ok = await post("/.dalan/passkey/approve", { code: typed });
      toast("approved", "ok", { site: ok.site });
      code.value = "";
    } catch (failure) {
      if (failure && failure.error === "code_not_found") toast("codeNotFound", "error");
      else toast(failed(failure), "error");
    } finally { approve.disabled = false; }
  }
  approve.addEventListener("click", send);
  code.addEventListener("keydown", event => { if (event.key === "Enter") { event.preventDefault(); send(); } });

  fresh(false);
})();
