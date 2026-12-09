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
