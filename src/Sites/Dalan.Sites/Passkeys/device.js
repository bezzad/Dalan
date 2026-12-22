// SITE-61, SITE-62: the device page: a QR of a one-time link on load and on "New code" (drawn by this server, rule 7),
// the time left, Copy link, and the field that approves a computer. Every action ends in a toast.
(() => {
  const main = document.querySelector("main"), qr = document.getElementById("qr"), left = document.getElementById("left");
  const copy = document.getElementById("copy"), again = document.getElementById("new"), toastBox = document.getElementById("toast");
  const code = document.getElementById("code"), approve = document.getElementById("approve");
  const english = document.documentElement.lang === "en";
  const t = (fa, en) => english ? en : fa;
  const back = main.dataset.back || "/";
  document.getElementById("back").href = back.startsWith("/") && !back.startsWith("//") ? back : "/";
  let url = "", end = 0, timer = 0, hide = 0;

  function toast(text, kind) {
    clearTimeout(hide);
    toastBox.textContent = text;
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
  const failed = failure => failure && failure.error === "too_many_attempts"
    ? t("تعداد تلاش‌ها از حد مجاز گذشت. یک دقیقه صبر کنید.", "Too many tries. Wait a minute.")
    : t("درخواست انجام نشد. دوباره تلاش کنید.", "It did not work. Try again.");

  function tick() {
    const ms = end - Date.now();
    if (ms <= 0) {
      clearInterval(timer); qr.hidden = true; copy.hidden = true;
      left.textContent = t("وقت تمام شد. «کد جدید» را بزنید.", "Time is up. Press New code.");
      return;
    }
    const s = Math.ceil(ms / 1000);
    left.textContent = Math.floor(s / 60) + ":" + String(s % 60).padStart(2, "0");
  }

  function draw(svg) {
    // The server's own SVG (PasskeyLinks.Svg); parsed as SVG, so nothing in it runs.
    const picture = new DOMParser().parseFromString(svg, "image/svg+xml").documentElement;
    if (picture.nodeName.toLowerCase() !== "svg") throw new Error("not an svg");
    qr.replaceChildren(document.importNode(picture, true));
  }

  async function fresh(byHand) {
    again.disabled = true;
    try {
      const made = await post("/.dalan/passkey/device", {});
      url = made.url; end = Date.parse(made.expires_at);
      draw(made.svg); qr.hidden = false; copy.hidden = false;
      clearInterval(timer); timer = setInterval(tick, 1000); tick();
      if (byHand) toast(t("کد جدید ساخته شد.", "A new code is ready."), "ok");
    } catch (failure) {
      if (failure && failure.error === "passkey_required") return location.replace("/.dalan/passkey?r=" + encodeURIComponent(location.pathname));
      toast(failed(failure), "error");
    } finally { again.disabled = false; }
  }

  copy.addEventListener("click", async () => {
    try { await navigator.clipboard.writeText(url); toast(t("پیوند کپی شد.", "The link is copied."), "ok"); }
    catch { toast(t("کپی خودکار انجام نشد. پیوند را دستی کپی کنید.", "Could not copy. Copy the link by hand."), "error"); }
  });
  again.addEventListener("click", () => fresh(true));

  async function send() {
    const typed = code.value.trim();
    if (!/^[0-9]{6}$/.test(typed)) { toast(t("کد شش‌رقمی را وارد کنید.", "Type the six-digit code."), "error"); code.focus(); return; }
    approve.disabled = true;
    try {
      const ok = await post("/.dalan/passkey/approve", { code: typed });
      toast(t("کامپیوتر «" + ok.site + "» تأیید شد.", "The computer of «" + ok.site + "» is approved."), "ok");
      code.value = "";
    } catch (failure) {
      if (failure && failure.error === "code_not_found") toast(t("این کد پیدا نشد یا مهلت آن تمام شده است.", "This code was not found, or it is too old."), "error");
      else toast(failed(failure), "error");
    } finally { approve.disabled = false; }
  }
  approve.addEventListener("click", send);
  code.addEventListener("keydown", event => { if (event.key === "Enter") { event.preventDefault(); send(); } });

  fresh(false);
})();
