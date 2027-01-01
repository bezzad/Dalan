import { iconChat } from "./buttonIcons-fixture";
import { ownerPath, samples } from "./ownerIcons-fixture";
// Rules: CON-374, CON-342, CON-303, CON-302, CON-301, CON-289, CON-288, CON-282, CON-276, CON-272, CON-274, CON-271, CON-266, CON-254, CON-253, CON-248, CON-229, CON-230, CON-231, CON-126, CON-127, CON-129, CON-201, CLI-184, CLI-195, CLI-196, CLI-197, CLI-209
// docs/UI.md "Alignment" in a real browser, both languages: rows of a list share both edges; the icon buttons of one group
// have one size, one centre line and equal gaps; a row's actions sit at one distance from the row's end; RTL mirrors LTR.
// Every problem is named, so one run lists them all. Also CON-126: threads live inside their session (a Threads button).
import { expect, test, type Page } from "@playwright/test";
import { builtFixture } from "./built-fixture";
import { appFixture, loginFixture } from "./oauth-fixture";
import { FIXED_NOW, IDS, projects, sessions } from "./session-fixture";

type Lang = "en" | "fa";
const TOL = 1;  // px

/** Measures groups in the page. rows: lists whose rows share both edges; groups: controls on one centre line (same size
 * when `same`), equal gaps when `gaps`; acts: [row selector, action selector] at one distance from the row's end. */
async function problems(page: Page, spec: { rows?: string[]; groups?: { sel: string; same?: boolean; gaps?: boolean }[]; acts?: [string, string][] }) {
  return page.evaluate(({ spec, tol }) => {
    const out: string[] = [];
    const rtl = document.documentElement.dir === "rtl";
    const seen = (el: Element) => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0 && getComputedStyle(el).visibility !== "hidden"; };
    const name = (el: Element) => el.id ? "#" + el.id : el.tagName.toLowerCase() + "." + [...el.classList].join(".") + (el.getAttribute("aria-label") ? `[${el.getAttribute("aria-label")}]` : "");
    const all = (sel: string) => [...document.querySelectorAll(sel)].filter(seen);
    const off = (a: number, b: number) => Math.abs(a - b) > tol;
    for (const sel of spec.rows ?? []) {
      const rows = all(sel).map((el) => [el, el.getBoundingClientRect()] as const);
      if (!rows.length) out.push(`${sel}: no rows`);
      const [first, r0] = rows[0] ?? [];
      for (const [el, r] of rows.slice(1))
        if (off(r.left, r0!.left) || off(r.right, r0!.right)) out.push(`${sel}: ${name(el)} edges ${r.left}..${r.right} vs ${name(first!)} ${r0!.left}..${r0!.right}`);
    }
    for (const g of spec.groups ?? []) {
      const els = all(g.sel);
      if (!els.length) { out.push(`${g.sel}: nothing to measure`); continue; }
      const boxes = els.map((el) => el.getBoundingClientRect()), b0 = boxes[0], mid = (b: DOMRect) => (b.top + b.bottom) / 2;
      boxes.forEach((b, i) => {
        if (off(mid(b), mid(b0))) out.push(`${g.sel}: ${name(els[i])} centre ${mid(b)} vs ${name(els[0])} ${mid(b0)}`);
        if (g.same && (off(b.width, b0.width) || off(b.height, b0.height))) out.push(`${g.sel}: ${name(els[i])} ${b.width}×${b.height} vs ${name(els[0])} ${b0.width}×${b0.height}`);
      });
      if (g.gaps && boxes.length > 2) {
        const sorted = [...boxes].sort((a, b) => a.left - b.left), gaps = sorted.slice(1).map((b, i) => b.left - sorted[i].right);
        if (gaps.some((x) => off(x, gaps[0]))) out.push(`${g.sel}: unequal gaps ${gaps.join(", ")}`);
      }
    }
    for (const [rowSel, actSel] of spec.acts ?? []) {
      const ends: [string, number][] = [];
      for (const row of all(rowSel)) {
        const acts = [...row.querySelectorAll(actSel)].filter(seen);
        if (!acts.length) continue;
        const r = row.getBoundingClientRect(), boxes = acts.map((a) => a.getBoundingClientRect());
        const end = rtl ? Math.min(...boxes.map((b) => b.left)) - r.left : r.right - Math.max(...boxes.map((b) => b.right));
        ends.push([name(row) + (row.getAttribute("data-sid") ?? ""), end]);
        if (end > 32) out.push(`${rowSel}: actions of ${name(row)} are ${end}px from the row's end (mirrored wrong?)`);
        const mid = (b: DOMRect) => (b.top + b.bottom) / 2;
        boxes.forEach((b, i) => {
          if (off(mid(b), mid(boxes[0])) || off(b.height, boxes[0].height) || off(b.width, boxes[0].width)) out.push(`${rowSel}: ${name(acts[i])} not the size or line of ${name(acts[0])}`);
        });
      }
      for (const [n, e] of ends) if (off(e, ends[0][1])) out.push(`${rowSel}: ${n} actions ${e}px from the end vs ${ends[0][1]}px`);
    }
    if (document.documentElement.scrollWidth > document.documentElement.clientWidth + 1) out.push("the page scrolls sideways");
    return out;
  }, { spec, tol: TOL });
}

/* ---- the console ---- */
const THREADS = (lang: Lang) => [
  { id: "a31000t1-bbbb-cccc-dddd-eeeeeeeeeeee", thread_of: IDS.work, thread_title: lang === "fa" ? "رفع ورود" : "Fix login", busy: true, active: "console", waiting: false },
  { id: "a31000t2-bbbb-cccc-dddd-eeeeeeeeeeee", thread_of: IDS.work, thread_title: lang === "fa" ? "نوشتن تست" : "Write the test", busy: false, active: "", waiting: false },
  { id: "a31000t3-bbbb-cccc-dddd-eeeeeeeeeeee", thread_of: IDS.idle, thread_title: lang === "fa" ? "مرور" : "Review", busy: true, active: "console", waiting: false },
].map((x) => ({ ...sessions(lang)[1], ...x, title: x.thread_title, project: "Dalan", archived: false, allowed: true, prs: [] }));

async function openConsole(page: Page, lang: Lang, path: string, width = 375, extra: object[] = []) {
  await page.setViewportSize({ width, height: 800 });
  await page.clock.setFixedTime(new Date(FIXED_NOW * 1000));
  await page.addInitScript((l) => { localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", "light"); }, lang);
  await page.route("**/console/api/state", async (route) => {
    const state = await (await route.fetch()).json(); state.projects = projects; await route.fulfill({ json: state });
  });
  await page.route("**/console/api/sessions", (route) => route.fulfill({ json: [...sessions(lang), ...THREADS(lang), ...extra] }));
  await page.goto(path);
  await page.evaluate(async () => { await document.fonts.ready; });
}

for (const lang of ["en", "fa"] as const) {
  test(`CON-126 the Sessions tab lists sessions only; a Threads button before Archive opens the threads (${lang})`, async ({ page }) => {
    await openConsole(page, lang, "/console/#sessions");
    await expect(page.locator("#sessions .sess").first()).toBeVisible();
    for (const th of THREADS(lang)) await expect(page.locator(`#sessions .sess[data-sid="${th.id}"]`)).toHaveCount(0);
    const card = page.locator(`#sessions .sess[data-sid="${IDS.work}"]`);
    const acts = card.locator(".sess-act .icon-btn:not(.pin)");  // CON-156: Pin comes first, before these
    await expect(acts).toHaveCount(2);
    await expect(acts.nth(0)).toHaveClass(/threads-btn/);
    await expect(acts.nth(0).locator(".threads-n")).toHaveText(lang === "fa" ? "۲" : "2");
    await expect(acts.nth(1)).toHaveAttribute("aria-label", lang === "fa" ? "بایگانی" : "Archive");
    // just before Archive, on the inline-start side of it (RTL mirrored)
    const [a, b] = [(await acts.nth(0).boundingBox())!, (await acts.nth(1).boundingBox())!];
    if (lang === "fa") expect(a.x).toBeGreaterThanOrEqual(b.x + b.width); else expect(a.x + a.width).toBeLessThanOrEqual(b.x);
    // a session with no thread has no Threads button
    await expect(page.locator(`#sessions .sess[data-sid="${IDS.limited}"] .threads-btn`)).toHaveCount(0);
    await acts.nth(0).click();
    const sheet = page.locator("dialog.threads-sheet");
    await expect(sheet).toBeVisible();
    await expect(sheet.locator(".thread-row")).toHaveCount(2);
    await expect(sheet.locator(".thread-row").first()).toContainText(lang === "fa" ? "رفع ورود" : "Fix login");
    expect(await problems(page, { rows: ["dialog.threads-sheet .thread-row"], groups: [{ sel: "dialog.threads-sheet .pop-head > *" }] })).toEqual([]);
    await sheet.locator(".thread-row").first().click();
    await expect(sheet).toHaveCount(0);
    await expect.poll(() => page.evaluate("S.sid")).toBe(THREADS(lang)[0].id);
  });

  for (const width of [375, 1280]) {
    test(`CON-127 the console is aligned: header, list head, session cards, tabs (${lang}, ${width}px)`, async ({ page }) => {
      await openConsole(page, lang, "/console/#sessions", width);
      await expect(page.locator("#sessions .sess").first()).toBeVisible();
      expect(await problems(page, {
        rows: width < 800 ? ["#sessions > .sess, #sessions > .list-label"] : ["#sessions > .sess, #sessions > .list-label", "nav.tabs > button"],  // CON-154: a dock on a computer
        groups: [
          { sel: "#view-sessions .panel-head > h2, #view-sessions .panel-acts > button:not([hidden])" },  // CON-191: Select beside the column's collapse
          { sel: ".top > .anchor:not([hidden]) > button, .top > button" },
          { sel: "#view-sessions .list-head > :not([hidden])" },  // CON-191: Search and the app filter on one line, a phone too
          { sel: "#view-sessions .panel-acts > button:not([hidden])", same: true, gaps: true },
          { sel: "#sess-filters > .segment", same: true, gaps: true },  // CON-165: the filters, one line, one size
          ...(width < 800 ? [{ sel: ".tabs > button", same: true, gaps: true }] : []),  // CON-154, CON-201: the bottom bar on a phone
        ],
        acts: [["#sessions > .sess", ".sess-act .icon-btn"]],
      })).toEqual([]);
    });
  }

  test(`CON-127 CON-191 the console home and a chat bar are aligned (${lang})`, async ({ page }) => {
    await openConsole(page, lang, "/console/");
    await expect(page.locator("#home .chat-empty")).toBeVisible();
    await expect(page.locator("#home .sess")).toHaveCount(0);  // CON-191: the empty state, never a list of chats
    expect(await problems(page, {
      groups: [{ sel: ".top > .anchor:not([hidden]) > button, .top > button" }],
    })).toEqual([]);
  });
}

for (const lang of ["en", "fa"] as const) {
  for (const width of [320, 375, 1280]) {
    test(`CON-342 the app header's logo, name, version and usage pill share one centre line (${lang}, ${width}px)`, async ({ page }) => {
      await openConsole(page, lang, "/console/", width);
      await expect(page.locator(".top .brand strong")).toBeVisible();
      const line = { sel: ".top .brand-mark, .top .brand strong, .top .brand .brand-product, .top .brand .build, .top > .anchor:not([hidden]) > button" };
      expect(await problems(page, { groups: [line] })).toEqual([]);
      // the installed app (display-mode: standalone) has a larger top padding; the logo follows it
      await page.locator(".top").evaluate((el) => (el as HTMLElement).style.setProperty("--top-pad", "calc(env(safe-area-inset-top) + var(--console-size-22))"));
      expect(await problems(page, { groups: [line] })).toEqual([]);
    });
  }
}

for (const lang of ["en", "fa"] as const) {
  test(`CON-127 CON-148 an open chat is aligned: header, chat bar, thread cards, the threads list, composer (${lang})`, async ({ page }) => {
    await openConsole(page, lang, "/console/");
    await page.locator('.tabs [data-view="projects"]').click();  // CON-181: a project's chat opens from the Projects tab
    await page.locator("#projects .project-row").first().click();
    await page.locator("#input").fill("hello");
    await page.locator("#composer").evaluate((form) => (form as HTMLFormElement).requestSubmit());
    await expect(page.locator("#chat-title")).toBeVisible();
    await page.evaluate(`onEvent({ t: 'assistant', text: 'Two threads.', threads: ['Fix login', 'Write the test for the payment page and its gateway'] });
      onEvent({ t: 'thread', id: 't1', title: 'Fix login', state: 'working', sid: null });
      onEvent({ t: 'thread', id: 't2', title: 'Write the test for the payment page and its gateway', state: 'question', sid: 'x2' })`);
    await expect(page.locator(".thread-ref:not([hidden])")).toHaveCount(2);  // CON-148: under the answer
    await page.locator("#task-strip .task-chip").click();  // CON-216: the chip opens the threads
    await expect(page.locator("#threads-pop")).toBeVisible();
    expect(await problems(page, {
      rows: [".thread-ref", "#threads-pop .thread-card"],
      groups: [
        { sel: ".top > .anchor:not([hidden]) > button, .top > button" },
        // CON-163: the header is one row (the tile, the title's block, the actions); its actions share one centre line and gaps
        { sel: "#chat-mark, .chat-head, .chat-actions" },
        { sel: ".chat-actions > button, .chat-actions > .anchor > button", gaps: true },
        { sel: ".chat-actions > button, #more-anchor > button", same: true },
        { sel: "#threads-pop .pop-head > *" },
        // the message box's tools: one centre line under the text; attach and dictation one size
        { sel: ".composer-tools .icon-btn, .composer-tools .send-btn, #chat-model, #btn-ctx, #btn-effort" },
        { sel: ".composer-start .icon-btn", same: true },
      ],
    })).toEqual([]);
  });
}

for (const lang of ["en", "fa"] as const) for (const width of [375, 1280]) {
  test(`CON-158 the settings menu and the project gears are aligned (${lang}, ${width})`, async ({ page }) => {
    await openConsole(page, lang, "/console/#settings", width);
    await expect(page.locator("#set-home .set-menu")).toBeVisible();
    expect(await problems(page, { rows: ["#set-home .set-menu .set-row"], groups: [] })).toEqual([]);
    await page.locator('.tabs [data-view="projects"]').click();
    await expect(page.locator(".project-item").first()).toBeVisible();
    expect(await problems(page, { rows: width < 800 ? [".projects .project-item"] : [], groups: [{ sel: ".projects > .list-label + .project-item > *" }, { sel: ".projects > .list-label + .project-item + .project-item > *" }] })).toEqual([]);
  });
}

for (const lang of ["en", "fa"] as const) {
  test(`CON-157 the account panel's head and actions are aligned (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await openConsole(page, lang, "/console/");
    await page.locator("#btn-usage").click();
    await expect(page.locator("#usage-pop")).toBeVisible();
    expect(await problems(page, {
      rows: ["#usage-pop .usage-meters > *"],
      groups: [{ sel: "#usage-pop .pop-head > *" }, { sel: "#usage-pop .pop-actions > *", same: true, gaps: true }],
    })).toEqual([]);
  });
}

for (const lang of ["en", "fa"] as const) {
  test(`CON-271 the chat's account menu with its Codex rows is aligned (${lang})`, async ({ page }) => {
    const soon = (h: number) => new Date(Date.now() + h * 3600e3).toISOString();  // CON-301: the Codex rows' quota bars
    await page.route("**/console/api/codex-usage*", route => route.fulfill({ json: [{ name: "gpt", five_hour: { used: 4, resets_at: soon(2) }, seven_day: { used: 80, resets_at: soon(90) } }] }));
    await openConsole(page, lang, "/console/");
    await page.locator('.tabs [data-view="projects"]').click();
    await page.locator("#projects .project-row").first().click();
    await page.locator("#input").fill("hello");
    await page.locator("#composer").evaluate((form) => (form as HTMLFormElement).requestSubmit());
    await page.evaluate(`S.st.models = { ...S.st.models, codex_installed: true, engines_off: [] };
      S.st.codex_accounts = [{ name: "pc", label: "pc", ready: true }, { name: "gpt", label: "GPT work", ready: true }];
      S.codexAccount = "pc"; acctChip();`);
    await page.locator("#btn-usage").click();
    await expect(page.locator('#acct-pop [data-choice="codex:gpt"]')).toBeVisible();
    await expect(page.locator('#acct-pop [data-choice="codex:gpt"] .meter.mini')).toHaveCount(2);
    expect(await problems(page, {
      rows: ["#acct-pop .acct-menu > .account-option"],
      groups: [{ sel: '#acct-pop [data-choice="codex:gpt"] .selection-row > *' },
        { sel: "#acct-pop .pop-head > :is(.pop-refresh, .pop-close)", same: true }],  // CON-318: Refresh beside Close, one size
    })).toEqual([]);
  });
}

// CON-303: the six-dot grips of the account menu rows share one column and sit on the row's first line; in AI accounts the
// grip, the provider icon, the name and the check are on one centre line.
for (const lang of ["en", "fa"] as const) {
  test(`CON-303 the account grips are aligned in the menu and in AI accounts (${lang})`, async ({ page }) => {
    await page.route("**/console/api/codex-usage*", route => route.fulfill({ json: [] }));
    await openConsole(page, lang, "/console/");
    await page.locator('.tabs [data-view="projects"]').click();
    await page.locator("#projects .project-row").first().click();
    await page.locator("#input").fill("hello");
    await page.locator("#composer").evaluate((form) => (form as HTMLFormElement).requestSubmit());
    await page.evaluate(`S.st.models = { ...S.st.models, codex_installed: true, engines_off: [] };
      S.st.accounts = [{ name: "pc", label: "pc" }, { name: "work", label: "Work" }, { name: "home", label: "Home" }];
      S.st.codex_accounts = [{ name: "pc", label: "pc", ready: true }, { name: "gpt", label: "GPT work", ready: true }, { name: "side", label: "Side", ready: true }];
      S.account = "work"; S.codexAccount = "gpt"; acctChip();`);
    await page.locator("#btn-usage").click();
    await expect(page.locator("#acct-pop .account-option > .grip")).toHaveCount(4);
    expect(await problems(page, {
      rows: ["#acct-pop .acct-menu > .account-option", "#acct-pop .account-option > .grip"],
      groups: [{ sel: '#acct-pop [data-choice="work"] > .grip, #acct-pop [data-choice="work"] > .selection-row' },
        { sel: '#acct-pop [data-choice="codex:side"] > .grip, #acct-pop [data-choice="codex:side"] > .selection-row' }],
    })).toEqual([]);
    await page.keyboard.press("Escape");
    await page.evaluate(`location.hash = "#settings/accounts"`);
    await expect(page.locator("#card-accounts")).toBeVisible();
    await page.evaluate(`S.st.models = { ...S.st.models, codex_installed: true, engines_off: [] };
      S.st.accounts = [{ name: "pc", label: "pc" }, { name: "work", label: "Work" }, { name: "home", label: "Home" }];
      S.st.codex_accounts = [{ name: "pc", label: "pc", ready: true }, { name: "gpt", label: "GPT work", ready: true }, { name: "side", label: "Side", ready: true }];
      renderAccounts();`);
    await expect(page.locator("#card-accounts .acct-card .grip")).toHaveCount(4);
    expect(await problems(page, {
      groups: [{ sel: '#card-accounts .acct-card[data-account="home"] .acct-pick > :not(input)' },
        { sel: '#card-accounts .acct-card[data-provider="codex"][data-account="side"] .acct-pick > :not(input)' }],
    })).toEqual([]);
  });
}

for (const lang of ["en", "fa"] as const) {
  test(`CON-127 CON-150 CON-161 the grouped thread cards and their line above the box are aligned (${lang})`, async ({ page }) => {
    const tk = (state: string, priority = "normal") => [{ id: "k" + state, task: "x", priority, created: 1, state }];
    const threads = [{ id: "t1", title: "Fix login", state: "done", sid: "s1", tasks: tk("done") },
      { id: "t2", title: "Write the test for the payment page and its gateway", state: "working", sid: "s2", tasks: tk("running", "high"),
        steps: [{ text: "Read the page", state: "done" }, { text: "Write the test", state: "running" }, { text: "Run it", state: "pending" }] },
      { id: "t3", title: "Docs", state: "queued", sid: null, tasks: tk("queued", "low") }];
    await page.route("**/console/api/threads?*", route => route.fulfill({ json: { main: "fixture", threads } }));
    await openConsole(page, lang, "/console/");
    await page.locator('.tabs [data-view="projects"]').click();  // CON-181: a project's chat opens from the Projects tab
    await page.locator("#projects .project-row").first().click();
    await page.locator("#input").fill("hello");
    await page.locator("#composer").evaluate((form) => (form as HTMLFormElement).requestSubmit());
    await page.evaluate("S.sid = 'fixture'; loadThreads()");
    await page.locator("#task-strip .task-chip").click();
    await expect(page.locator("#threads-pop .thread-card")).toHaveCount(3);
    expect(await problems(page, {
      rows: ["#threads-pop .thread-card, #threads-pop .thread-group-toggle", "#threads-pop .step-row"],
      groups: [{ sel: "#task-strip > button" }, { sel: '#threads-pop .thread-card[data-group="running"] .task-act', same: true }],
      acts: [["#threads-pop .thread-card", ".thread-card-acts"]],
    })).toEqual([]);
  });
}

// CON-289: the line above the box is as wide as the message box, on one centre line, mirrored in Persian
for (const lang of ["en", "fa"] as const) {
  for (const width of [390, 1366]) {
    test(`CON-289 the current thread's line is as wide as the message box (${lang}, ${width})`, async ({ page }) => {
      const tk = (state: string) => [{ id: "k" + state, task: "x", priority: "normal", created: 1, state }];
      const threads = [{ id: "t1", title: "Write the test for the payment page and its gateway", state: "working", sid: "s1", tasks: tk("running") },
        { id: "t2", title: "Docs", state: "queued", sid: null, tasks: tk("queued") }];
      await page.route("**/console/api/threads?*", route => route.fulfill({ json: { main: "fixture", threads } }));
      await openConsole(page, lang, "/console/", width);
      await page.locator('.tabs [data-view="projects"]').click();
      await page.locator("#projects .project-row").first().click();
      await page.locator("#input").fill("hello");
      await page.locator("#composer").evaluate((form) => (form as HTMLFormElement).requestSubmit());
      await page.evaluate("S.sid = 'fixture'; loadThreads()");
      await expect(page.locator("#task-strip .task-line")).toBeVisible();
      expect(await problems(page, {
        rows: ["#task-strip, #composer"],
        groups: [{ sel: "#task-strip > button" }, { sel: "#task-strip .task-line > *" }],
      })).toEqual([]);
    });
  }
}

test("CON-127 the check names a tab 2 px lower than the others", async ({ page }) => {
  await openConsole(page, "en", "/console/#sessions", 375);
  await expect(page.locator("#sessions .sess").first()).toBeVisible();
  await page.locator('.tabs [data-view="term"]').evaluate((b) => { (b as HTMLElement).style.position = "relative"; (b as HTMLElement).style.top = "2px"; });
  const found = await problems(page, { groups: [{ sel: ".tabs > button" }] });
  expect(found.join("\n")).toContain("Terminal");
});

/* ---- the site ---- */
for (const lang of ["en", "fa"] as const) {
  for (const width of [375, 1280]) {
    test(`CLI-184 the site header tools and the list rows are aligned (${lang}, ${width}px)`, async ({ page }) => {
      await page.setViewportSize({ width, height: 800 });
      await page.addInitScript((l) => localStorage.setItem("dalan.lang", l), lang);
      await page.goto("/");
      await expect(page.locator("header .tools").first()).toBeVisible();
      expect(await problems(page, { groups: [{ sel: "header .tools > *" }, { sel: "header .tools > button.round", same: true, gaps: true }] }), "home").toEqual([]);
      await page.context().addCookies([{ name: "full", value: "1", url: "http://localhost:4173" }]);
      await page.goto("/dashboard/bots");
      await expect(page.locator(".bot-list li").first()).toBeVisible();
      expect(await problems(page, { rows: [".bot-list > li"], groups: [{ sel: "header .tools > *" }] }), "bots").toEqual([]);
      const first = appFixture();
      const second = { ...first, client_id: first.client_id.slice(0, -1) + "A", name: "نمونه", client_type: "public" };
      await page.route("**/api/oauth/apps", route => route.fulfill({ json: { apps: [first, second] } }));
      await page.goto("/dashboard/apps");
      await expect(page.locator(".login-app-list .line")).toHaveCount(2);
      expect(await problems(page, { rows: [".login-app-list .line", ".login-app-list .app-logo"] }), "login apps").toEqual([]);
      await page.locator(".login-app-new").click();
      await expect(page.locator(".login-app-form .choice")).toHaveCount(2);
      expect(await problems(page, { rows: [".login-app-form .choice", ".login-app-form .app-field"] }), "app registration").toEqual([]);
      await page.route("**/api/oauth/clients", route => route.fulfill({ json: loginFixture() }));
      await page.goto("/dashboard/apps/mysite");
      await expect(page.locator(".oauth-rules .choice")).toHaveCount(12);
      expect(await problems(page, { rows: [".oauth-rules .setting-row", ".oauth-rules .choice"] }), "login rules").toEqual([]);
    });
  }
}

/* ---- CLI-196: My consoles: the rows share both edges; the name block and the state badge sit on one centre line ---- */
for (const lang of ["en", "fa"] as const) {
  test(`CLI-196 the My consoles rows are aligned (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 360, height: 740 });
    await page.addInitScript((l) => localStorage.setItem("dalan.lang", l), lang);
    await page.context().addCookies([{ name: "full", value: "1", url: "http://localhost:4173" }]);
    await page.route("**/api/sites", route => route.fulfill({ json: { domain: "localhost", scheme: "http", tunnel_url: "", sites: [
      { id: 3, name: "terminal", url: "http://terminal.localhost", online: true, login_mode: "passkey", locked: false },
      { id: 4, name: "laptop", url: "http://laptop.localhost", online: false, login_mode: "passkey", locked: true }] } }));
    await page.goto("/dashboard/consoles");
    await expect(page.locator(".console-list > li")).toHaveCount(2);
    expect(await problems(page, { rows: [".console-list > li"] }), "consoles").toEqual([]);
    // In each row the name block and the state badge sit on one centre line.
    expect(await page.locator(".console-list > li > .line").evaluateAll(lines => lines.flatMap(line => {
      const mid = (e: Element) => { const r = e.getBoundingClientRect(); return (r.top + r.bottom) / 2; };
      return Math.abs(mid(line.querySelector(".who")!) - mid(line.querySelector(".badge")!)) > 1 ? [line.textContent] : [];
    })), "consoles badge line").toEqual([]);
  });
}

/* ---- CON-191: one list under one label (out of access last); the app filter beside Search picks an app ---- */
const MORE = (lang: Lang) => ["b31290a1", "b31290a2", "b31290a3"].map((p, i) => ({
  ...sessions(lang)[4], limited: false, id: p + "-bbbb-cccc-dddd-eeeeeeeeeeee", origin: "external", source: i < 2 ? "app:ArcaneBot" : "other",
  title: `Unattended MR 829${i} review`, last_activity: FIXED_NOW - 4000 - i }));
for (const lang of ["en", "fa"] as const) {
  test(`CON-191 the chat list is one label over its cards; the app filter picks an app (${lang})`, async ({ page }) => {
    const fa = lang === "fa";
    await openConsole(page, lang, "/console/#sessions", 1280, MORE(lang));
    await expect(page.locator("#sessions .sec-head")).toHaveCount(0);
    const labels = page.locator("#sessions > .list-label");
    await expect(labels).toHaveText(fa ? ["گفت‌وگوهای عمومی", "بیرون از دسترس (فقط مشاهده)"] : ["General conversations", "Out of access (view only)"]);
    expect(await page.locator("#sessions > *").first().evaluate((el) => el.classList.contains("list-label"))).toBe(true);
    const mr = page.locator("#sessions .sess", { hasText: "Unattended MR 8290 review" });
    await expect(mr).toBeVisible();
    await page.locator("#source-filter").selectOption("app:ArcaneBot");
    await expect(mr).toBeVisible();
    await expect(page.locator("#sessions .sess", { hasText: "Unattended MR 8292 review" })).toHaveCount(0);
    for (const chip of await page.locator("#sessions .sess:not(.off) .sess-badge.app").all()) await expect(chip).toHaveText("ArcaneBot");
    expect(await problems(page, { rows: ["#sessions > .sess, #sessions > .list-label"] })).toEqual([]);
  });
}

/** CON-189, CON-253: the words of every visible control with text sit in its middle, top to bottom (the owner saw labels
 * stuck to the top: a button, then the Device type select on an iPhone). Buttons, chips, badges, pills, tabs and rows are
 * measured from their text nodes (Range rects). A select's words cannot be measured (they are drawn by the engine) and
 * WebKit draws them at the top of the content box of an appearance:none select, so its words are put where WebKit puts
 * them: under its top border and padding, one line high. `tol` px; one line only (a title with a note is a list row). */
const TEXT_CONTROLS = "button, a.button, summary, .chip, .badge, .status-pill, .pr-badge, .sess-badge, .tabs > button, [role=tab], [role=radio], .acct-chip, .model-chip";
async function offCentre(page: Page, tol = 1) {
  return page.evaluate(({ sel, tol }) => {
    const out: string[] = [];
    const seen = (el: Element) => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0 && getComputedStyle(el).visibility !== "hidden"; };
    const label = (el: Element) => `${el.tagName.toLowerCase()}${el.id ? "#" + el.id : ""}${el.classList.length ? "." + [...el.classList].join(".") : ""} "${(el.textContent ?? "").trim().slice(0, 30)}"`;
    for (const s of document.querySelectorAll<HTMLSelectElement>("select")) {
      if (!seen(s) || s.multiple || s.size > 1) continue;
      const r = s.getBoundingClientRect(), c = getComputedStyle(s);
      const lh = c.lineHeight === "normal" ? parseFloat(c.fontSize) * 1.2 : parseFloat(c.lineHeight);
      const top = r.top + parseFloat(c.borderTopWidth) + parseFloat(c.paddingTop);
      const d = top + lh / 2 - (r.top + r.bottom) / 2;
      if (Math.abs(d) > tol) out.push(`${label(s)}: ${d.toFixed(1)}px off the middle (padding ${c.paddingTop}/${c.paddingBottom}, line ${lh}px, box ${r.height}px)`);
    }
    for (const b of document.querySelectorAll<HTMLElement>(sel)) {
      if (!seen(b) || b.closest("select, .msg, .md, pre, code")) continue;
      const r = b.getBoundingClientRect();
      const walker = document.createTreeWalker(b, NodeFilter.SHOW_TEXT);
      let top = Infinity, bottom = -Infinity, node: Node | null;
      const lines = new Set<number>();
      while ((node = walker.nextNode())) {
        const parent = node.parentElement;
        if (!node.textContent?.trim() || !parent?.offsetParent || getComputedStyle(parent).position === "absolute") continue;  // a count on the corner
        if (parent !== b && parent.closest(sel) !== b) continue;  // an inner control is measured on its own
        const range = document.createRange(); range.selectNodeContents(node);
        for (const t of range.getClientRects()) if (t.height) { top = Math.min(top, t.top); bottom = Math.max(bottom, t.bottom); lines.add(Math.round(t.top / 4)); }
      }
      if (top === Infinity || lines.size > 1) continue;
      for (const svg of b.querySelectorAll("svg")) {  // an icon over the words (the menu) is part of the content
        if (svg.closest(sel) !== b) continue;
        const t = svg.getBoundingClientRect();
        if (t.height && getComputedStyle(svg).position !== "absolute") { top = Math.min(top, t.top); bottom = Math.max(bottom, t.bottom); }
      }
      const d = (top + bottom) / 2 - (r.top + r.bottom) / 2;
      if (Math.abs(d) > tol) out.push(`${label(b)}: ${d.toFixed(1)}px off the middle`);
    }
    return out;
  }, { sel: TEXT_CONTROLS, tol });
}

/* ---- CON-253: the words of every console control sit in its middle, on every page, both languages, a phone and a computer ---- */
const PAGES = ["#sessions", "#projects", "#settings", "#settings/general", "#settings/accounts", "#settings/models", "#settings/memory",
  "#settings/plugins", "#settings/devices", "#settings/network", "#settings/appearance", "#settings/language", "#settings/console"];
for (const lang of ["en", "fa"] as const) for (const width of [390, 1280]) {
  test(`CON-253 the words of every control sit in its middle, a select too (${lang}, ${width})`, async ({ page }) => {
    test.setTimeout(90_000);
    await openConsole(page, lang, "/console/#sessions", width);
    await expect(page.locator("#sessions .sess").first()).toBeVisible();
    const found: string[] = [];
    for (const hash of PAGES) {
      await page.evaluate((h) => { location.hash = h; }, hash);
      await page.waitForTimeout(150);
      if (hash === "#settings/devices") await expect(page.locator("#dev-kind")).toBeVisible();  // the owner's select (Add a device)
      found.push(...(await offCentre(page)).map((x) => `${hash}: ${x}`));
    }
    // a project's own settings: its model and option selects
    await page.evaluate(() => { location.hash = "#projects"; });
    await page.locator(".project-item").first().hover();
    await page.locator(".project-item .project-gear").first().click();
    await expect(page.locator("dialog.ps-dialog")).toBeVisible();
    await page.waitForTimeout(150);
    found.push(...(await offCentre(page)).map((x) => `project settings: ${x}`));
    await page.keyboard.press("Escape");
    await expect(page.locator("dialog.ps-dialog")).toHaveCount(0);
    // an open chat: the composer's chips and buttons
    await page.evaluate(() => { location.hash = "#projects"; });
    await page.locator("#projects .project-row").first().click();
    await page.locator("#input").fill("hello");
    await page.locator("#composer").evaluate((form) => (form as HTMLFormElement).requestSubmit());
    await expect(page.locator("#chat-title")).toBeVisible();
    found.push(...(await offCentre(page)).map((x) => `chat: ${x}`));
    expect(found).toEqual([]);
  });
}

test("CON-253 the check names a select whose words sit at the top", async ({ page }) => {
  await openConsole(page, "en", "/console/#settings/devices", 390);
  await expect(page.locator("#dev-kind")).toBeVisible();
  await page.locator("#dev-kind").evaluate((s) => { (s as HTMLElement).style.paddingBlock = "0"; (s as HTMLElement).style.minHeight = "44px"; });
  expect((await offCentre(page)).join("\n")).toContain("dev-kind");
  await page.locator("#dev-kind").evaluate((s) => { (s as HTMLElement).style.paddingBlock = ""; (s as HTMLElement).style.minHeight = ""; });
  await page.locator("#btn-add-device").evaluate((b) => { (b as HTMLElement).style.paddingBlockStart = "6px"; });
  expect((await offCentre(page)).join("\n")).toContain("btn-add-device");
});

for (const lang of ["en", "fa"] as const) for (const width of [375, 1280]) {
  test(`CON-189 button words sit in the middle and the desktop menu keeps its labels (${lang}, ${width})`, async ({ page }) => {
    await openConsole(page, lang, "/console/#settings", width);
    await page.locator("#set-home .set-row").first().waitFor();
    expect(await offCentre(page)).toEqual([]);
    await page.goto("/console/#projects");
    await expect(page.locator("#view-projects")).toBeVisible();
    expect(await offCentre(page)).toEqual([]);
    const on = page.locator('.tabs [data-view="projects"]');
    await expect(on).toHaveAttribute("aria-current", "page");
    const label = on.locator("span[data-t]");
    if (width >= 800) {
      await expect(label).toBeVisible();  // the dock shows its words on a computer, whatever the phone setting
      const mark = await on.evaluate((b) => { const s = getComputedStyle(b, "::before"); return { w: s.width, bg: s.backgroundColor, c: s.content }; });
      expect(mark.c).not.toBe("none");  // the active item's mark on the wall side
      expect(mark.w).toBe("3px");
    }
  });
}

/* ---- CON-248 (m268): the settings pages added since m260: rows of a box share both edges, a page's head on one line,
   the Token history filters each one centre line ---- */
for (const lang of ["en", "fa"] as const) for (const width of [375, 1280]) {
  test(`CON-248 the newer settings pages are aligned: rows, heads, filters (${lang}, ${width})`, async ({ page }) => {
    const now = Math.floor(Date.now() / 1000);
    await page.route("**/console/api/usage/history*", route => route.fulfill({ json: { days: 30, engine: "all", source: "all", from: now - 30 * 86400,
      sources: [{ source: "console", processed: 60_000, sessions: 2 }, { source: "cli", processed: 10_000, sessions: 1 }],
      total: { input: 1, cache_read: 69_997, cache_write: 1, output: 1, processed: 70_000, sessions: 3 },
      engines: [{ engine: "claude", input: 1, cache_read: 69_997, cache_write: 1, output: 1, processed: 70_000, sessions: 3 }],
      models: [{ model: "claude-opus-5-5", engine: "claude", input: 1, cache_read: 69_997, cache_write: 1, output: 1, processed: 70_000 }],
      series: Array.from({ length: 30 }, (_, i) => ({ at: now - (30 - i) * 86400, claude: 1000, codex: 0 })),
      by_day: [{ day: "2026-12-09", claude: 70_000, codex: 0, processed: 70_000 }] } }));
    await openConsole(page, lang, "/console/#settings/general", width);
    await expect(page.locator("#card-general")).toBeVisible();
    // on a phone the head wraps under Back on purpose (its title and line), so the one-line check is for a wide screen
    const bar = width > 800 ? [{ sel: ".set-bar > :not([hidden])" }] : [];
    for (const [p, rows] of [["general", "#card-general .set-box > .set-row"], ["console", "#card-console .set-box > *"], ["devices", "#card-devices .set-sec"],
      ["appearance", "#card-appearance .set-box > *"], ["language", "#card-language .set-sec"]] as const) {
      await page.evaluate((x) => { location.hash = "#settings/" + x; }, p);
      await expect(page.locator("#card-" + p)).toBeVisible();
      expect(await problems(page, { rows: [rows], groups: bar }), p).toEqual([]);
    }
    await page.evaluate(() => { location.hash = "#settings/tokens"; });
    await expect(page.locator("#card-tokens .hist-row").first()).toBeVisible();
    expect(await problems(page, { rows: ["#card-tokens .hist-row"], groups: width > 800 ? [
      { sel: "#card-tokens .hist-row:nth-child(1) > *, #card-tokens .hist-row:nth-child(1) .chip" },
      { sel: "#card-tokens .hist-row:nth-child(2) > *, #card-tokens .hist-row:nth-child(2) .chip" },
      { sel: "#card-tokens .hist-row:nth-child(1) .chip", same: false, gaps: true }] : [] }), "tokens").toEqual([]);
  });
}

/* ---- CON-229: the English words of a control sit on the middle of its box (Vazirmatn's own metrics put capitals ~.11em high) ---- */
test("CON-229 the English capitals sit on the middle of the line box", async ({ page }) => {
  await openConsole(page, "en", "/console/#sessions", 375);
  await expect(page.locator("#sessions .sess").first()).toBeVisible();
  const off = await page.evaluate(async () => {
    await document.fonts.load('550 100px "Vazirmatn Latin"', "HEH");
    const span = document.createElement("span");
    span.style.cssText = "font: 550 100px/200px var(--console-font); display: inline-block; white-space: nowrap; position: absolute; inset-block-start: 0; inset-inline-start: 0";
    const probe = document.createElement("i");   // zero size, on the baseline: its bottom is the baseline
    probe.style.cssText = "display: inline-block; inline-size: 0; block-size: 0";
    span.append("HEH", probe); document.body.append(span);
    const box = span.getBoundingClientRect(), baseline = probe.getBoundingClientRect().bottom;
    const ctx = document.createElement("canvas").getContext("2d")!;
    ctx.font = getComputedStyle(span).font;
    const cap = ctx.measureText("H").actualBoundingBoxAscent;
    span.remove();
    return (baseline - cap / 2) - (box.top + box.height / 2);   // positive: the capitals sit low
  });
  expect(Math.abs(off), `capitals are ${off.toFixed(1)}px (of 100px) off the middle`).toBeLessThan(2);
});

/* ---- CON-230: a long name never widens a list: its rows keep the column and their buttons stay on screen ---- */
for (const lang of ["en", "fa"] as const) for (const width of [320, 375, 1280]) {
  test(`CON-230 the project list and the chat list keep their column with a long name (${lang}, ${width})`, async ({ page }) => {
    await openConsole(page, lang, "/console/#projects", width);
    await expect(page.locator("#projects .project-item").nth(2)).toBeVisible();
    for (const hash of ["#projects", "#sessions"]) {
      await page.evaluate((h) => { location.hash = h; }, hash);
      const list = page.locator(hash === "#projects" ? "#projects" : "#sessions");
      await expect(list).toBeVisible();
      const found = await list.evaluate((el) => {
        const out: string[] = [], box = el.getBoundingClientRect();
        if (el.scrollWidth > el.clientWidth + 1) out.push(`${el.id} scrolls sideways: ${el.scrollWidth} > ${el.clientWidth}`);
        for (const row of el.querySelectorAll<HTMLElement>(".project-item, .sess, .project-item button")) {
          const r = row.getBoundingClientRect();
          if (r.width && (r.left < box.left - 1 || r.right > box.right + 1)) out.push(`${row.className}: ${Math.round(r.left)}..${Math.round(r.right)} outside ${Math.round(box.left)}..${Math.round(box.right)}`);
        }
        return out;
      });
      expect(found, hash).toEqual([]);
    }
  });
}

/* ---- CON-231: Search keeps room for its icon on both sides and its empty box takes the page's direction; the app filter shows its words ---- */
for (const lang of ["en", "fa"] as const) {
  test(`CON-231 Search and the app filter fit at 320 (${lang})`, async ({ page }) => {
    await openConsole(page, lang, "/console/#sessions", 320);
    await expect(page.locator("#sessions .sess").first()).toBeVisible();
    const found = await page.evaluate(() => {
      const out: string[] = [];
      const search = document.querySelector<HTMLInputElement>("#search")!, filter = document.querySelector<HTMLSelectElement>("#source-filter")!;
      const icon = search.parentElement!.querySelector("svg")!.getBoundingClientRect(), box = search.getBoundingClientRect();
      const page = getComputedStyle(document.documentElement).direction;
      if (getComputedStyle(search).direction !== page) out.push(`an empty Search box is ${getComputedStyle(search).direction} in a ${page} page`);
      const start = page === "rtl" ? box.right - icon.right : icon.left - box.left;
      const s = getComputedStyle(search), room = Math.min(parseFloat(s.paddingLeft), parseFloat(s.paddingRight));
      if (room < start + icon.width) out.push(`the placeholder starts ${room}px in, under the icon (${start + icon.width}px)`);
      const ctx = document.createElement("canvas").getContext("2d")!, f = getComputedStyle(filter);
      ctx.font = f.font;
      const words = ctx.measureText(filter.selectedOptions[0].textContent!).width, width = filter.getBoundingClientRect().width;
      if (width < words + 24) out.push(`the app filter is ${Math.round(width)}px for ${Math.round(words)}px of words and its arrow`);   // 24: its arrow
      return out;
    });
    expect(found).toEqual([]);
  });
}

/* ---- CON-231: the model chip's words follow their own direction: a Persian text ends in an ellipsis, not at its first word ---- */
test("CON-231 the model chip label takes the direction of its words (fa)", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 700 });
  await page.addInitScript(() => { localStorage.setItem("dalan.lang", "fa"); localStorage.setItem("dalan.theme", "light"); });
  await page.goto("/console/");
  await page.locator('.tabs [data-view="projects"]').click();
  await page.locator("#projects .project-row").first().click();
  await page.locator("#input").fill("hello");
  await page.locator("#composer").evaluate((form) => (form as HTMLFormElement).requestSubmit());
  const label = page.locator("#chat-model .acct-label");
  await expect(label).toBeVisible();
  // CON-419: only a chat with no known strong model has no name to show (CON-442)
  await page.evaluate("onEvent({ t: 'state', engine: 'claude', model: 'default', effort: 'default', busy: false, cwd: S.cwd })");
  await expect(label).toHaveText("مدل هنوز انتخاب نشده");
  expect(await label.evaluate((el) => getComputedStyle(el).direction)).toBe("rtl");
});

// CON-254: a project's main chat has no grey line under its name; the state dot sits on the name's line, after it (at its
// inline end), and the name's centre is the project tile's centre; RTL mirrors LTR
for (const lang of ["en", "fa"] as const) for (const width of [390, 1280]) {
  test(`CON-254 a main chat's header: no subtitle, the dot after the name, the name centred on the tile (${lang}, ${width})`, async ({ page }) => {
    await openConsole(page, lang, "/console/", width);
    await page.locator('.tabs [data-view="projects"]').click();
    await page.locator("#projects .project-row").first().click();
    await expect(page.locator("#chat-title .title-text")).toBeVisible();
    await expect(page.locator("#chat-project")).toBeHidden();
    await expect(page.locator(".chat-role")).toHaveCount(0);
    await expect(page.locator(".chat-head")).not.toContainText(lang === "fa" ? "پایدار" : "Persistent");
    const dot = page.locator("#chat-state");
    await expect(dot).toBeVisible();
    await expect(dot).toHaveAttribute("title", /.+/);  // the state in words
    await expect(page.locator("#chat-mark .proj-icon")).toBeVisible();  // the tile is drawn a moment after the title
    const mid = (b: { y: number; height: number }) => b.y + b.height / 2;
    // the three boxes in one read: the header is drawn again on each state event, so separate reads can meet a removed part
    const [tile, name, d] = await page.evaluate(() => ["#chat-mark .proj-icon", "#chat-title .title-text", "#chat-state"].map((s) => {
      const { x, y, width, height } = document.querySelector(s)!.getBoundingClientRect();
      return { x, y, width, height };
    }));
    expect(Math.abs(mid(name) - mid(tile))).toBeLessThanOrEqual(1);
    expect(Math.abs(mid(d) - mid(name))).toBeLessThanOrEqual(1);
    if (lang === "en") { expect(d.x).toBeGreaterThanOrEqual(name.x + name.width - 1); expect(name.x).toBeGreaterThan(tile.x + tile.width - 1); }
    else { expect(d.x + d.width).toBeLessThanOrEqual(name.x + 1); expect(name.x + name.width).toBeLessThan(tile.x + 1); }
    expect(await problems(page, { groups: [{ sel: "#chat-mark, .chat-head, .chat-actions" }, { sel: "#chat-title .title-text, #chat-state" }] })).toEqual([]);
  });
}

// CON-266: the top of Settings › Plugins: the project, the count and Add custom plugin share the cards' edges and one centre
// line on a computer; on a phone the project is a full row and the count and the button share the next row, edge to edge;
// the line under them starts on the same edge; RTL mirrors LTR
const PLUGINS = { missing: 0, custom: [],
  plugins: [{ id: "rtk", url: "https://github.com/rtk-ai/rtk", installed: true, can_install: true, job: null }],
  projects: ["Dalan", "Shop"].map((name) => ({ name, folder: "/tmp/" + name, custom: [],
    tools: ["rtk", "openspec", "playwright", "codebase-memory"].map((id) => ({ id, url: "https://github.com/o/" + id, group: "code", on: id !== "playwright", job: null })) })) };
for (const lang of ["en", "fa"] as const) for (const width of [390, 1280]) {
  test(`CON-266 the top of the Plugins page is aligned (${lang}, ${width})`, async ({ page }) => {
    await page.route("**/console/api/plugins", (route) => route.fulfill({ json: PLUGINS }));
    await openConsole(page, lang, "/console/#settings/plugins", width);
    await expect(page.locator("#card-plugins .plugin-card").first()).toBeVisible();
    await expect(page.locator("#plugin-project")).toBeVisible();
    const edges = ["#card-plugins .plugin-toolbar, #card-plugins .plugin-intro, #card-plugins .plugin-grid"];
    if (width < 600) {
      expect(await problems(page, { rows: [...edges, "#card-plugins .plugin-project, #card-plugins .plugin-head-acts"], groups: [{ sel: "#card-plugins .plugin-head-acts > *" }] })).toEqual([]);
      // the count at the start edge, the button at the end edge (mirrored in Persian)
      const off = await page.evaluate(() => {
        const rtl = document.documentElement.dir === "rtl", r = (s: string) => document.querySelector(s)!.getBoundingClientRect();
        const bar = r("#card-plugins .plugin-toolbar"), pill = r("#card-plugins .plugin-head-acts .status-pill"), add = r("#btn-add-plugin"), pick = r("#plugin-project");
        const start = (b: DOMRect) => rtl ? bar.right - b.right : b.left - bar.left, end = (b: DOMRect) => rtl ? b.left - bar.left : bar.right - b.right;
        return [start(pill), end(add), start(pick), end(pick)];
      });
      for (const x of off) expect(Math.abs(x)).toBeLessThanOrEqual(1);
    } else {
      expect(await problems(page, { rows: edges, groups: [{ sel: "#plugin-project, #card-plugins .plugin-head-acts > *" }] })).toEqual([]);
      const order = await page.evaluate(() => {
        const r = (s: string) => document.querySelector(s)!.getBoundingClientRect();
        return { rtl: document.documentElement.dir === "rtl", pick: r("#plugin-project").left, add: r("#btn-add-plugin").left };
      });
      expect(order.rtl ? order.pick > order.add : order.pick < order.add).toBe(true);
    }
    // the page's own line under the title starts where the title starts, beside the icon
    const head = await page.evaluate(() => {
      const rtl = document.documentElement.dir === "rtl", r = (s: string) => document.querySelector(s)!.getBoundingClientRect();
      const title = r("#set-title"), desc = r("#set-desc");
      return rtl ? title.right - desc.right : desc.left - title.left;
    });
    expect(Math.abs(head)).toBeLessThanOrEqual(1);
  });
}

// CON-276, CON-288: the message toolbar (hover) and its menu (right click): one size, one centre line, equal gaps; the toolbar at the same
// distance from each message's end edge (mirrored in Persian); the menu's rows share both edges. A computer and a narrow window.
for (const lang of ["en", "fa"] as const) for (const width of [390, 1280]) {
  test(`CON-276 the message toolbar and menu are aligned (${lang}, ${width})`, async ({ page }) => {
    await openConsole(page, lang, "/console/", width);
    await page.locator('.tabs [data-view="projects"]').click();
    await page.locator("#projects .project-row").first().click();
    await expect(page.locator("#input")).toBeVisible();
    await page.evaluate(`onEvent({ t: 'user', text: 'Check the tests', at: ${FIXED_NOW} }); onEvent({ t: 'assistant', text: 'They pass.', at: ${FIXED_NOW + 5} })`);
    for (const sel of ["#messages .msg.user", "#messages .msg.assistant"]) {
      await page.locator(sel).first().hover();
      await expect(page.locator(".msg-tools")).toBeVisible();
      expect(await problems(page, {
        groups: [{ sel: ".msg-tools > button", same: true, gaps: true }],
        acts: [[".msg.has-tools", ".msg-tools"]],
      })).toEqual([]);
      // CON-288: the toolbar never covers the message's words, and the list's top never cuts it
      expect(await page.evaluate(() => {
        const tools = document.querySelector(".msg-tools")!.getBoundingClientRect(), msg = document.querySelector(".msg.has-tools")!.getBoundingClientRect();
        const box = document.querySelector("#messages")!.getBoundingClientRect(), out: string[] = [];
        if (tools.bottom > msg.top + 1 && tools.top < msg.bottom - 1) out.push(`toolbar ${tools.top}-${tools.bottom} over message ${msg.top}-${msg.bottom}`);
        if (tools.top < box.top - 1 || tools.bottom > box.bottom + 1) out.push(`toolbar ${tools.top}-${tools.bottom} cut by the list ${box.top}-${box.bottom}`);
        return out;
      })).toEqual([]);
    }
    await page.locator("#messages .msg.assistant").first().click({ button: "right" });
    await expect(page.locator(".msg-menu:not(.gallery-menu)")).toBeVisible();
    expect(await problems(page, { rows: ['.msg-menu:not(.gallery-menu) > [role="menuitem"], .msg-menu:not(.gallery-menu) > .menu-sep'] })).toEqual([]);
    // CON-285: the quick reactions are one row of one size and equal gaps; the chips under an answer share one centre line
    await page.keyboard.press("Escape");
    await page.locator("#messages .msg.assistant").first().hover();
    await page.locator(".msg-tools .msg-react").click();
    await expect(page.locator(".msg-menu.react-row:not(.gallery-menu)")).toBeVisible();
    expect(await problems(page, { groups: [{ sel: ".msg-menu.react-row:not(.gallery-menu) > .react-pick", same: true, gaps: true }] })).toEqual([]);
    await page.locator(".msg-menu.react-row:not(.gallery-menu) > .react-pick").nth(1).click();
    await page.locator("#messages .msg.assistant").first().hover();
    await page.locator(".msg-tools .msg-react").click();
    await page.locator(".msg-menu.react-row:not(.gallery-menu) > .react-pick").nth(4).click();
    expect(await problems(page, { groups: [{ sel: "#messages .msg.assistant .reactions > .react-chip", same: true, gaps: true }] })).toEqual([]);
  });
}

// CON-272, CON-274: Summarize and clear sits beside the context ring, one size and one centre line; the summary's thread lines share both edges.
for (const lang of ["en", "fa"] as const) for (const width of [390, 1280]) {
  test(`CON-272 CON-274 the Summarize and clear button and the summary block are aligned (${lang}, ${width})`, async ({ page }) => {
    await openConsole(page, lang, "/console/", width);
    await page.locator('.tabs [data-view="projects"]').click();
    await page.locator("#projects .project-row").first().click();
    await page.locator("#input").fill("hello");
    await page.locator("#composer").evaluate((form) => (form as HTMLFormElement).requestSubmit());
    await expect(page.locator("#chat-title")).toBeVisible();
    await page.evaluate(`S.sid = 'align-sum'; onEvent({ t: 'ctx', used: 50000, max: 200000 });
      onEvent({ t: 'thread', id: 's1', title: 'Fix the bottom padding of the main menu bar', state: 'done', sid: 'x1', prs: [{ n: 547, state: 'merged' }], summary: 'v2.134.0', created: 1 });
      onEvent({ t: 'thread', id: 's2', title: 'New page', state: 'working', sid: 'x2', created: 2 });
      onEvent({ t: 'clear', state: 'done', summary: { kind: 'summary', at: ${FIXED_NOW}, open: ['Finish the page'], decisions: ['Keep green'], questions: [] } })`);
    await expect(page.locator("#btn-clear")).toBeVisible();
    await expect(page.locator(".chat-summary .sum-thread")).toHaveCount(2);
    expect(await problems(page, {
      rows: [".chat-summary .sum-thread"],
      groups: [
        { sel: ".composer-tools .icon-btn, .composer-tools .send-btn, #chat-model, #btn-ctx, #btn-clear, #btn-effort" },
        { sel: "#btn-ctx, #btn-clear, #btn-effort", same: true },
        { sel: ".chat-summary .sum-threads > li:first-child > .sum-thread > *" },
      ],
    })).toEqual([]);
  });
}

// CON-374: the reasoning gauge sits between Summarize and clear and the model, never on Send, on a phone, a narrow phone and landscape.
for (const lang of ["en", "fa"] as const) for (const [width, height] of [[320, 640], [360, 740], [390, 844], [740, 360]]) {
  test(`CON-374 the reasoning gauge sits before the model (${lang}, ${width}x${height})`, async ({ page }) => {
    await openConsole(page, lang, "/console/", width);
    await page.setViewportSize({ width, height });
    await page.locator('.tabs [data-view="projects"]').click();
    await page.locator("#projects .project-row").first().click();
    await page.locator("#input").fill("hello");
    await page.locator("#composer").evaluate((form) => (form as HTMLFormElement).requestSubmit());
    await expect(page.locator("#chat-title")).toBeVisible();
    await page.evaluate(`S.sid = 'align-effort'; onEvent({ t: 'ctx', used: 50000, max: 200000 })`);
    await expect(page.locator("#btn-clear")).toBeVisible();
    await expect(page.locator("#btn-effort")).toBeVisible();
    for (const busy of [false, true]) {
      await page.evaluate((b) => { (document.querySelector("#btn-stop") as HTMLElement).hidden = !b; }, busy);
      const order = await page.evaluate(() => {
        const ids = ["#btn-clear", "#btn-effort", "#chat-model", "#btn-send"];
        const boxes = ids.map((id) => document.querySelector(id)!.getBoundingClientRect());
        const rtl = document.documentElement.dir === "rtl", out: string[] = [];
        for (let i = 1; i < boxes.length; i++) {
          const [a, b] = [boxes[i - 1], boxes[i]];
          if (rtl ? b.right > a.left + 1 : b.left < a.right - 1) out.push(`${ids[i]} is not after ${ids[i - 1]}`);
        }
        const tools = [...document.querySelectorAll(".composer-tools button")].filter((el) => {
          const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0;
        });
        tools.forEach((x, i) => {
          const a = x.getBoundingClientRect();
          if (a.left < -1 || a.right > innerWidth + 1) out.push(`${x.id || x.className} leaves the screen`);
          for (const y of tools.slice(i + 1)) {
            const b = y.getBoundingClientRect();
            if (a.left < b.right - 1 && b.left < a.right - 1 && a.top < b.bottom - 1 && b.top < a.bottom - 1) out.push(`${x.id || x.className} overlaps ${y.id || y.className}`);
          }
        });
        return out;
      });
      expect(order).toEqual([]);
      // CON-380: no two buttons of the bar touch; Send stays further from the model chip
      const gaps = await page.evaluate(() => {
        const vis = [...document.querySelectorAll(".composer-tools button")].filter((el) => {
          const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0;
        }).map((el) => ({ id: el.id || el.className, r: el.getBoundingClientRect() })).sort((a, b) => a.r.left - b.r.left);
        const out: string[] = [];
        for (let i = 1; i < vis.length; i++) {
          const gap = vis[i].r.left - vis[i - 1].r.right;
          const need = /send|stop/.test(vis[i].id) && /model/.test(vis[i - 1].id) ? 15 : 7;
          if (gap < need) out.push(`${vis[i - 1].id} and ${vis[i].id} are ${gap}px apart`);
        }
        return out;
      });
      expect(gaps).toEqual([]);
      expect(await problems(page, {
        groups: [
          { sel: ".composer-tools .icon-btn, .composer-tools .send-btn, #chat-model, #btn-ctx, #btn-clear, #btn-effort" },
          { sel: "#btn-ctx, #btn-clear, #btn-effort", same: true },
        ],
      })).toEqual([]);
    }
  });
}

for (const lang of ["en", "fa"] as const) {
  for (const width of [375, 1280]) {
    test(`CON-282 a missing program's box and a found one's row are aligned (${lang}, ${width})`, async ({ page }) => {
      const prog = (id: string, found: boolean) => ({ found, path: found ? "/home/test/.local/bin/" + id : "", version: found ? "2.1.400" : "", can_install: true, blocked: "",
        command: "curl -fsSL https://claude.ai/install.sh | bash", page: "https://code.claude.com/docs/en/setup", job: null });
      await page.route("**/console/api/programs", (route) => route.fulfill({ json: { claude: prog("claude", false), codex: prog("codex", true) } }));
      await openConsole(page, lang, "/console/", width);
      await expect(page.locator("#home-programs .program-box")).toBeVisible();
      expect(await problems(page, {
        rows: ["#home-programs .program-box > :not(.program-acts)"],
        groups: [{ sel: "#home-programs .program-acts > *" }, { sel: "#home-programs .program-title > *" }],
      })).toEqual([]);
      await page.goto("/console/#settings/accounts");
      await expect(page.locator("#acct-programs .program-row")).toBeVisible();
      expect(await problems(page, {
        rows: ["#acct-programs > *"],
        groups: [{ sel: "#acct-programs .program-row > :not(.program-name)" }],
      })).toEqual([]);
    });
  }
}

for (const lang of ["en", "fa"] as const) {
  test(`CLI-184 CLI-191 login reference cards share their edges (${lang})`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
    await page.goto("/guide/login");
    await expect(page.locator(".login-reference > section")).toHaveCount(23);
    for (const width of [320, 1280]) {
      await page.setViewportSize({ width, height: 800 });
      expect(await problems(page, { rows: [".login-reference > .card"] })).toEqual([]);
    }
  });
}

test.describe("CLI-192 showcase", () => {
  // The app's service worker answers the JSON itself, past page.route.
  test.use({ serviceWorkers: "block" });
  for (const lang of ["en", "fa"] as const) {
  test(`CLI-184 CLI-192 showcase cards and link buttons align (${lang})`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
    await page.route("**/built-with-dalan.json", route => route.fulfill({ json: [builtFixture, builtFixture] }));
    await page.goto("/showcase");
    await expect(page.locator(".built article")).toHaveCount(2);
    expect(await problems(page, { rows: [".built article"], groups: [{ sel: ".built article:first-of-type .row a" }] })).toEqual([]);
  });
}
});

for (const lang of ["en", "fa"]) for (const width of [390, 1280]) {
  test(`CLI-184 CLI-209 the admin showcase rows and their actions align (${lang}, ${width})`, async ({ page }) => {
    await page.setViewportSize({ width, height: 844 });
    await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
    await page.context().addCookies([{ name: "persona", value: "admin", url: "http://localhost:4173" }]);
    await page.goto("/dashboard/admin/showcase");
    await expect(page.locator(".showcase-group .rows li").first()).toBeVisible();
    expect(await problems(page, {
      rows: [".showcase-group", ".showcase-sites-admin .rows li", ".showcase-bots-admin .rows li"],
      groups: [{ sel: ".showcase-sites-admin li:first-child [data-act]", gaps: true }, { sel: ".showcase-bots-admin li:first-child [data-act]", gaps: true }],
    })).toEqual([]);
  });
}

for (const lang of ["en", "fa"]) for (const theme of ["light", "dark"]) {
  test(`CON-127 CON-424 Network badges and actions align in ${lang} ${theme}`, async ({ page }) => {
    await page.addInitScript(([l, th]) => {
      localStorage.setItem("dalan.lang", l);
      localStorage.setItem("dalan.theme", th);
    }, [lang, theme]);
    const profiles = [{ id: "a", name: "Home", type: "ssh" }, { id: "b", name: "Office".repeat(6), type: "v2ray", kind: "shadowsocks" }];
    await page.route("**/api/network", route => route.fulfill({ json: {
      mode: "ssh", state: "green", active: "a", profiles, version: "1", max: 0, pings: { a: { state: "ok", ms: 120, tone: "good" } }
    } }));
    await page.goto("/console/#settings/network");
    const rows = page.locator("#network-list .net-row");
    await expect(rows).toHaveCount(2);
    await expect(page.locator("#card-network .net-head .note")).toHaveCount(0);
    await expect(page.locator("#network-new")).toBeEnabled();
    for (const [width, height] of [[320, 740], [390, 844], [740, 360], [1280, 900]]) {
      await page.setViewportSize({ width, height });
      // across 900 px the console draws Settings again (app.js, WS): measure the new rows, not the ones just taken off the page
      await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))));
      const edges = await rows.evaluateAll(items => items.map(row => {
        const box = (s: string) => row.querySelector(s)!.getBoundingClientRect();
        const meta = box(".net-meta"), actions = box(".net-acts");
        const rtl = document.dir === "rtl";
        return { start: rtl ? meta.right : meta.left, end: rtl ? actions.left : actions.right,
          beside: rtl ? box(".net-kind-icon").left - box(".dev-name bdi").right : box(".dev-name bdi").left - box(".net-kind-icon").right,
          below: meta.top >= box(".dev-name").bottom - 1 && !!row.querySelector(".net-meta .status-pill") };
      }));
      expect(edges.every(e => e.below)).toBe(true);
      for (const e of edges) expect(Math.abs(e.beside - 8), `the name beside its icon, ${width}px`).toBeLessThanOrEqual(1);   // a Latin name stays beside its icon in RTL too
      for (const k of ["start", "end"] as const) expect(Math.abs(edges[0][k] - edges[1][k])).toBeLessThanOrEqual(1);
      const [ping, add] = await page.locator("#card-network .net-head button").evaluateAll(items => items.map(b => b.getBoundingClientRect().toJSON()));
      if (width > 320 || ping.bottom > add.top) expect(Math.abs(ping.y + ping.height / 2 - add.y - add.height / 2)).toBeLessThanOrEqual(1);
      // CON-424: Test ping alone at the start edge of the head and of each row, the other actions at the end edge
      const places = await page.locator("#card-network .net-head, #network-list .net-row").evaluateAll(boxes => boxes.map(box => {
        const rtl = document.dir === "rtl", b = box.getBoundingClientRect(), style = getComputedStyle(box);
        const left = b.left + parseFloat(style.paddingLeft), right = b.right - parseFloat(style.paddingRight);
        const [first, ...rest] = [...box.querySelectorAll("button")].map(e => e.getBoundingClientRect());
        const middle = (r: DOMRect) => r.top + r.height / 2;
        const line = rest.filter(r => Math.abs(middle(r) - middle(first)) <= 1);
        return { ping: !!box.querySelector("button")!.matches("#network-ping, .net-ping-one"),
          start: Math.abs(rtl ? right - first.right : first.left - left),
          end: Math.abs(rtl ? Math.min(...rest.map(r => r.left)) - left : right - Math.max(...rest.map(r => r.right))),
          oneLine: line.length === rest.length,
          apart: rest.every(r => r.top >= first.bottom || (rtl ? r.right <= first.left - 4 : r.left >= first.right + 4)) };
      }));
      expect(places).toHaveLength(3);
      for (const p of places) {
        expect(p, `${width}px`).toMatchObject({ ping: true, apart: true });
        expect(p.start, `Test ping from the start edge, ${width}px`).toBeLessThanOrEqual(1);
        expect(p.end, `the other actions from the end edge, ${width}px`).toBeLessThanOrEqual(1);
        if (width > 320) expect(p.oneLine, `one centre line, ${width}px`).toBe(true);
      }
      expect(await page.locator("#card-network").evaluate(e => e.scrollWidth <= e.clientWidth + 1)).toBe(true);
    }
  });
}

for (const lang of ["en", "fa"]) {
  test(`CLI-184 CLI-197 site cards share edges and buttons align (${lang})`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
    await page.goto("/showcase");
    const cards = page.locator(".showcase-sites article");
    await expect(cards.first()).toBeVisible();
    await page.setViewportSize({ width: 320, height: 740 });
    expect(await problems(page, { rows: [".showcase-sites h2, .showcase-sites article"] })).toEqual([]);
    await page.setViewportSize({ width: 1280, height: 900 });
    expect(await problems(page, { groups: [{ sel: ".showcase-sites article:nth-of-type(-n+2) a" }] })).toEqual([]);
  });
}

for (const lang of ["en", "fa"]) {
  test(`CLI-184 CLI-215 chat controls and the single-line box align (${lang})`, async ({ page }) => {
    await page.addInitScript(l => localStorage.setItem("dalan.lang", l), lang);
    await page.goto("/@mofidbot");
    await expect(page.locator("form.compose .dictate")).toBeVisible();
    await page.evaluate(() => document.fonts.ready);
    for (const width of [320, 740, 1280]) {
      await page.setViewportSize({ width, height: width === 740 ? 360 : 740 });
      for (const text of ["", "Hi"]) {
        await page.locator("form.compose textarea").fill(text);
        expect(await problems(page, { groups: [
          { sel: "form.compose > button, form.compose textarea", gaps: true },
          { sel: 'form.compose > button[type="button"]', same: true },
        ] })).toEqual([]);
      }
    }
  });
}

for (const lang of ["en", "fa"]) {
  test(`CLI-184 CLI-218 caption actions align (${lang})`, async ({ page }) => {
    await page.addInitScript(l => localStorage.setItem("dalan.lang", l), lang);
    await page.goto("/@mofidbot");
    await expect(page.locator("form.compose")).toBeVisible();
    await page.locator("form.compose input[type=file]").setInputFiles("fixtures/speech/en_us.wav");
    await expect(page.locator(".pending .transcribe")).toBeVisible();
    await page.evaluate(() => document.fonts.ready);
    for (const width of [320, 740, 1280]) {
      await page.setViewportSize({ width, height: 740 });
      expect(await problems(page, { groups: [{ sel: ".pending button" }] })).toEqual([]);
      expect(await page.locator(".pending").evaluate(e => e.scrollWidth <= e.clientWidth + 1)).toBe(true);
      // One line for this name, on a phone above the hint and the buttons; never letter by letter.
      expect(await page.locator(".pending").evaluate(e => e.getBoundingClientRect().height)).toBeLessThanOrEqual(110);
    }
  });
}

// Rule: CLI-227
for (const lang of ["en", "fa"]) for (const theme of ["light", "dark"]) {
  test(`CLI-184 CLI-227 owner icon rows and controls align (${lang}, ${theme})`, async ({ page }) => {
    await samples(page);
    await page.context().addCookies([{ name: "full", value: "1", url: "http://localhost:4173" }]);
    await page.addInitScript(({ lang, theme }) => {
      localStorage.setItem("dalan.lang", lang);
      localStorage.setItem("dalan.theme", theme);
      localStorage.setItem("dalan.consent", "required");
    }, { lang, theme });
    await page.goto(ownerPath);
    const card = page.locator(".button-icons");
    await expect(card.locator("li")).toHaveCount(3);
    await page.evaluate(() => document.fonts.ready);
    for (const [width, height] of [[320, 740], [740, 360], [1280, 900]]) {
      await page.setViewportSize({ width, height });
      const row = ".button-icons li";
      expect(await problems(page, {
        rows: [row],
        groups: [1, 2, 3].flatMap(n => [
          { sel: row + `:nth-child(${n}) .acts button`, gaps: true },
          { sel: row + `:nth-child(${n}) .icon-sample`, same: true },
        ]),
        acts: [[row, ".acts"]],
      }), String(width)).toEqual([]);
      const fits = () => card.evaluate(el => el.scrollWidth <= el.clientWidth + 1);
      expect(await fits()).toBe(true);
      await card.locator("li:last-child .acts button:nth-child(2)").last().click();
      await expect(card.locator("form")).toBeVisible();
      expect(await fits()).toBe(true);
      await card.locator("form button.cancel").click();
    }
  });
}

for (const lang of ["en", "fa"] as const) for (const theme of ["light", "dark"]) {
  test(`CLI-184 CLI-229 chat icon centres, equal cells and direction (${lang}, ${theme})`, async ({ page }) => {
    await iconChat(page, lang);
    await page.context().addCookies([{ name: "live", value: "1", url: "http://localhost:4173" }]);
    await page.addInitScript(({ lang, theme }) => {
      localStorage.setItem("dalan.lang", lang);
      localStorage.setItem("dalan.theme", theme);
    }, { lang, theme });
    await page.goto("/@mofidbot");
    await expect(page.locator(".button-icon")).toHaveCount(8);
    await page.evaluate(() => document.fonts.ready);
    for (const [width, height] of [[320, 740], [390, 844], [740, 360], [1280, 900]]) {
      await page.setViewportSize({ width, height });
      const issues = await page.locator(".row.keys, .row.inline").evaluateAll(rows => {
        const errors: string[] = [];
        for (const row of rows) {
          const first = row.firstElementChild!.getBoundingClientRect();
          for (const button of row.children) {
            const box = button.getBoundingClientRect();
            const check = (ok: boolean, what: string) => { if (!ok) errors.push(what + " " + button.outerHTML); };
            check(Math.abs(box.width - first.width) <= 1 && Math.abs(box.height - first.height) <= 1, "equal");
            check(button.scrollWidth <= button.clientWidth + 1, "overflow");
            const icon = button.querySelector(".button-icon");
            if (!icon) continue;
            const glyph = icon.getBoundingClientRect(), style = getComputedStyle(icon);
            check(Math.abs(glyph.top + glyph.height / 2 - box.top - box.height / 2) <= 1, "centre");
            check(style.transform === "none", "mirror");
            if (icon.classList.contains("icon-mask")) check(style.backgroundColor === getComputedStyle(button).color, "tint");
            const label = button.querySelector(".button-label");
            check(glyph.width === (label ? 20 : 24), "size");
            if (!label) continue;
            const text = label.getBoundingClientRect();
            check(Math.abs(text.top + text.height / 2 - box.top - box.height / 2) <= 1, "label centre");
            const gap = /[آ-ی]/.test(label.textContent!) ? glyph.left - text.right : text.left - glyph.right;
            check(Math.abs(gap - 8) <= 1, "start");
          }
        }
        return errors;
      });
      expect(issues, String(width)).toEqual([]);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width);
    }
    await page.emulateMedia({ forcedColors: "active" });
    await expect(page.locator(".inline .icon-mask").first()).toBeVisible();
  });
}
