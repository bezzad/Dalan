// CLI-205: a preview of Dalan Console a visitor can operate (docs/UI.md, "Console preview"). Made-up data, no server, no
// timers: nothing moves unless the person presses. The words are the console's own (agent/Dalan.Agent/Console/web/i18n.js),
// and it shows only what the table of openspec change m369 says works.
import { h } from "./dom.ts";
import { glyph, type GlyphName } from "./icon.ts";
import type { Lang } from "./pages.ts";
import { words } from "./story.ts";

type State = "working" | "blocked" | "stopped" | "done";

interface DemoText {
  title: string; badge: string; note: string; request: string; split: string; result: string;
  send: string; next: string; reset: string; stop: string; resume: string; halted: string;
  threads: string; routing: string; chosen: string; waitsFor: string; steps: string; back: string;
  account: string; fiveHour: string; weekly: string; noLimit: string; local: string;
  goesOn(name: string): string;
  carried(name: string): string;
  state: Record<State, string>;
  accounts: Record<"work" | "personal" | "team", string>;
  tier: Record<"strong" | "standard", string>;
  tasks: readonly { title: string; category: string; steps: readonly string[] }[];
}

const text: Record<Lang, DemoText> = {
  fa: {
    title: "خودتان امتحان کنید", badge: "نمایشی",
    note: "داده‌ها نمونه است. درخواست را بفرستید، تردها را باز کنید و حساب گفت‌وگو را عوض کنید.",
    request: "سایت را برای فصل جدید آماده کن: صفحه‌ی اصلی تازه، عکس‌های سبک‌تر و فرم تماس بدون خطا.",
    split: "کار را به چهار بخش تقسیم کردم. سه بخش هم‌زمان پیش می‌روند و بازبینی بعد از آن‌ها شروع می‌شود.",
    result: "هر چهار بخش تمام شد و نتیجه‌ها در همین گفت‌وگو است.",
    send: "ارسال درخواست", next: "گام بعد", reset: "از اول", stop: "توقف", resume: "ادامه",
    halted: "برای ادامه، ترد متوقف‌شده را دوباره راه بیندازید.",
    threads: "تردها", routing: "مسیریابی تسک", chosen: "مدل هر ترد بر اساس نوع کار و ظرفیت آزاد حساب‌ها انتخاب می‌شود.",
    waitsFor: "وابسته به", steps: "گام‌ها", back: "نتیجه‌ها به گفت‌وگوی اصلی برمی‌گردند",
    account: "اکانت این سشن", fiveHour: "۵ ساعته", weekly: "هفتگی", noLimit: "بدون محدودیت مصرف", local: "مدل محلی",
    goesOn: name => `این سشن با ${name} ادامه می‌دهد.`,
    carried: name => `گفت‌وگو به‌صورت متن به ${name} منتقل شد.`,
    state: { working: "در حال کار", blocked: "منتظر پیش‌نیاز", stopped: "متوقف شد", done: "تمام شد" },
    accounts: { work: "کار", personal: "شخصی", team: "تیم" },
    tier: { strong: "قوی", standard: "عادی" },
    tasks: [
      { title: "صفحه‌ی اصلی جدید", category: "رابط کاربری", steps: ["چیدمان صفحه", "متن‌های فارسی و انگلیسی", "نمایش در گوشی", "تست مرورگر"] },
      { title: "سبک کردن عکس‌ها", category: "ویرایش کوچک", steps: ["فهرست عکس‌ها", "تبدیل به WebP", "بررسی اندازه‌ها"] },
      { title: "رفع خطای فرم تماس", category: "رفع باگ", steps: ["پیدا کردن علت", "رفع و تست"] },
      { title: "بازبینی نهایی", category: "بازبینی", steps: ["مرور تغییرها", "اجرای همه‌ی تست‌ها"] },
    ],
  },
  en: {
    title: "Try it yourself", badge: "Demo",
    note: "The data is made up. Send the request, open the threads and switch the account of the chat.",
    request: "Get the site ready for the new season: a new home page, lighter images and a contact form that works.",
    split: "I split the work into four parts. Three run at the same time, and the review starts after them.",
    result: "All four parts are done, and their results are in this chat.",
    send: "Send the request", next: "Next step", reset: "Start over", stop: "Stop", resume: "Continue",
    halted: "Continue the stopped thread to go on.",
    threads: "Threads", routing: "Task routing", chosen: "Each thread gets its model by the kind of task and the room left in the accounts.",
    waitsFor: "Blocked by", steps: "Steps", back: "Results return to the main chat",
    account: "This session's account", fiveHour: "5-hour", weekly: "Weekly", noLimit: "No usage limit", local: "local model",
    goesOn: name => `This session goes on with ${name}.`,
    carried: name => `Moved to ${name}: the chat went as text.`,
    state: { working: "Working", blocked: "Blocked", stopped: "Stopped", done: "Done" },
    accounts: { work: "Work", personal: "Personal", team: "Team" },
    tier: { strong: "Strong", standard: "Standard" },
    tasks: [
      { title: "New home page", category: "Frontend", steps: ["Page layout", "Texts in two languages", "Phone view", "Browser tests"] },
      { title: "Lighter images", category: "Small edit", steps: ["List the images", "Convert to WebP", "Check the sizes"] },
      { title: "Fix the contact form", category: "Bug fix", steps: ["Find the reason", "Fix and test"] },
      { title: "Final review", category: "Review", steps: ["Read the changes", "Run all the tests"] },
    ],
  },
};

/** How each task runs; the last one waits for the others. */
const setups = [
  { engine: "claude", model: "Opus 5.6", effort: "high", account: "work", tier: "strong", after: [] },
  { engine: "codex", model: "GPT-5.6-sol", effort: "medium", account: "team", tier: "standard", after: [] },
  { engine: "claude", model: "Sonnet 5.6", effort: "medium", account: "personal", tier: "standard", after: [] },
  { engine: "claude", model: "Opus 5.6", effort: "high", account: "work", tier: "strong", after: [0, 1, 2] },
] as const;

const icons: Record<State, GlyphName> = { working: "pulse", blocked: "lock", stopped: "stop", done: "tick" };

export function consoleDemo(lang: Lang, n: (value: number) => string): HTMLElement {
  const t = text[lang];
  const say = (value: string) => words(lang, value);
  const percent = (value: number) => n(value) + (lang === "fa" ? "٪" : "%");
  const button = (label: string, onclick: () => void, kind = "small") => h("button", { type: "button", class: kind, onclick }, label);

  const done = t.tasks.map(() => 0);
  const stopped = t.tasks.map(() => false);
  let sent = false;
  let chosen = 0;

  const finished = (i: number) => done[i] === t.tasks[i]!.steps.length;
  const waits = (i: number) => (setups[i]!.after as readonly number[]).find(other => !finished(other));
  const stateOf = (i: number): State => finished(i) ? "done" : waits(i) !== undefined ? "blocked" : stopped[i] ? "stopped" : "working";

  // What a screen reader hears after a press.
  const status = h("p", { class: "sr-only", role: "status" });

  // The accounts of the chat, with what is used of each; a local model has no limit.
  const accounts = [
    { name: t.accounts.work, engine: "claude", used: [38, 54] },
    { name: t.accounts.personal, engine: "claude", used: [9, 21] },
    { name: `Codex · ${t.accounts.team}`, engine: "codex", used: [24, 40] },
    { name: `gemma4 · ${t.local}`, engine: "ollama", used: null },
  ];
  const usage = (used: readonly number[] | null) => used ? `${t.fiveHour} ${percent(used[0]!)} · ${t.weekly} ${percent(used[1]!)}` : t.noLimit;
  let current = 0;
  const accountName = h("span", { class: "console-account-name" });
  const account = h("button", { type: "button", class: "small console-account", "aria-expanded": "false", "aria-controls": "console-demo-accounts",
    onclick: () => openAccounts(panel.hidden !== false) }, accountName, glyph("down"));
  const options = accounts.map((entry, i) => h("button", { type: "button", class: "console-account-option",
    onclick: () => {
      openAccounts(false);
      account.focus();
      if (i === current) return;
      current = i;
      const line = entry.engine === "codex" ? t.carried(entry.name) : t.goesOn(entry.name);
      moved.replaceChildren("↪ ", ...say(line));
      moved.hidden = false;
      status.textContent = line;
      draw();
    } },
    h("strong", {}, ...say(entry.name)), h("span", { class: "note" }, usage(entry.used))));
  const panel = h("div", { id: "console-demo-accounts", class: "console-accounts", role: "group", "aria-label": t.account,
    onkeydown: event => {
      if ((event as KeyboardEvent).key !== "Escape") return;
      openAccounts(false);
      account.focus();
    } },
    h("p", { class: "label" }, t.account), ...options);
  function openAccounts(open: boolean): void {
    panel.hidden = !open;
    account.setAttribute("aria-expanded", String(open));
    if (open) options[current]!.focus();
  }
  panel.hidden = true;

  const moved = h("p", { class: "note console-moved" });
  moved.hidden = true;

  // The thread cards of the main chat.
  const refState = t.tasks.map(() => h("span", { class: "console-state" }));
  const refIcon = t.tasks.map(() => h("span", { class: "console-ref-icon", "aria-hidden": "true" }));
  const refs = t.tasks.map((task, i) => h("button", { type: "button", class: "console-ref",
    onclick: () => { chosen = i; draw(); status.textContent = `${task.title}: ${t.state[stateOf(i)]}`; } },
    refIcon[i]!, h("span", { class: "console-ref-title" }, ...say(task.title)), refState[i]!));
  const refList = h("div", { class: "console-refs", role: "group", "aria-label": t.threads }, ...refs);

  // The chosen thread.
  const title = h("h4", {});
  const state = h("span", { class: "console-state" });
  const meter = h("progress", { "aria-label": t.steps });
  const count = h("span", { class: "note" });
  const list = h("ol", { class: "console-steps", "aria-label": t.steps });
  const dependency = h("p", { class: "note console-waits" });
  const route = h("bdi", { dir: "ltr" });
  const kind = h("span", {});
  const hold = button("", () => {
    stopped[chosen] = !stopped[chosen];
    draw();
    status.textContent = `${t.tasks[chosen]!.title}: ${t.state[stateOf(chosen)]}`;
  });
  const detail = h("div", { class: "console-thread" },
    h("div", { class: "console-thread-head" }, title, state),
    h("div", { class: "console-meter" }, meter, count),
    list, dependency,
    h("details", { class: "console-route", open: true }, h("summary", {}, t.routing), h("p", { class: "note" }, route), h("p", { class: "note" }, kind)),
    h("div", { class: "row" }, hold),
    h("p", { class: "note" }, t.chosen));

  const request = h("p", { class: "console-bubble me" }, ...say(t.request));
  const split = h("p", { class: "console-bubble" }, ...say(t.split));
  const result = h("p", { class: "console-bubble console-result" }, ...say(t.result));
  const halted = h("p", { class: "note" }, t.halted);

  const send = button(t.send, () => {
    sent = true;
    draw();
    status.textContent = t.split;
    next.focus();
  }, "primary");
  const next: HTMLButtonElement = button(t.next, () => {
    for (const i of t.tasks.map((_, at) => at).filter(at => stateOf(at) === "working")) done[i]!++;
    draw();
    const all = done.every((_, i) => finished(i));
    status.textContent = all ? t.result : t.tasks.map((task, i) => `${task.title}: ${t.state[stateOf(i)]}`).join(lang === "fa" ? "، " : ", ");
    if (all) reset.focus();
  }, "primary");
  const reset: HTMLButtonElement = button(t.reset, () => {
    sent = false;
    chosen = 0;
    current = 0;
    done.fill(0);
    stopped.fill(false);
    moved.hidden = true;
    openAccounts(false);
    draw();
    status.textContent = t.request;
    send.focus();
  }, "");

  function draw(): void {
    const all = done.every((_, i) => finished(i));
    accountName.replaceChildren(...say(accounts[current]!.name), ...(accounts[current]!.used ? [` · ${percent(accounts[current]!.used![0]!)}`] : []));
    options.forEach((option, i) => option.setAttribute("aria-pressed", String(i === current)));
    send.hidden = sent;
    next.hidden = !sent || all;
    next.disabled = !t.tasks.some((_, i) => stateOf(i) === "working");
    reset.hidden = !sent;
    halted.hidden = !sent || all || !next.disabled;
    split.hidden = !sent;
    refList.hidden = !sent;
    result.hidden = !all;
    detail.hidden = !sent;
    refs.forEach((ref, i) => {
      const now = stateOf(i);
      ref.setAttribute("data-state", now);
      ref.setAttribute("aria-pressed", String(i === chosen));
      refState[i]!.textContent = t.state[now];
      refIcon[i]!.replaceChildren(glyph(icons[now]));
    });
    const now = stateOf(chosen);
    const task = t.tasks[chosen]!;
    const setup = setups[chosen]!;
    title.replaceChildren(...say(task.title));
    state.textContent = t.state[now];
    detail.setAttribute("data-state", now);
    meter.setAttribute("max", String(task.steps.length));
    meter.setAttribute("value", String(done[chosen]));
    count.textContent = percent(Math.round(done[chosen]! * 100 / task.steps.length));
    list.replaceChildren(...task.steps.map((step, i) => h("li",
      { "data-state": i < done[chosen]! ? "done" : i === done[chosen] && now === "working" ? "running" : "pending" },
      h("span", { class: "console-mark", "aria-hidden": "true" }), h("span", {}, ...say(step)))));
    const other = waits(chosen);
    dependency.hidden = other === undefined;
    dependency.replaceChildren(...(other === undefined ? [] : [t.waitsFor + " ", ...say(t.tasks[other]!.title)]));
    route.textContent = [setup.engine, setup.model, setup.effort, t.accounts[setup.account]].join(" · ");
    kind.textContent = `${task.category} · ${t.tier[setup.tier]}`;
    hold.hidden = now === "done" || now === "blocked";
    hold.textContent = stopped[chosen] ? t.resume : t.stop;
  }
  draw();

  return h("div", { class: "console-demo" },
    h("div", { class: "console-demo-head" }, h("h3", {}, t.title), h("span", { class: "badge console-badge" }, t.badge)),
    h("p", { class: "note" }, t.note),
    h("div", { class: "console-window" },
      h("div", { class: "console-bar" }, h("span", { class: "console-project" }, glyph("globe"), h("bdi", {}, "mysite")), account),
      panel,
      h("div", { class: "console-main" },
        h("div", { class: "console-chat" }, request, split, refList, result, moved, halted,
          h("div", { class: "row wrap" }, send, next, reset),
          h("p", { class: "note" }, t.back)),
        detail)),
    status);
}
