// Rules: CON-126, CON-127, CON-129, CLI-184
// docs/UI.md "Alignment" in a real browser, both languages: rows of a list share both edges; the icon buttons of one group
// have one size, one centre line and equal gaps; a row's actions sit at one distance from the row's end; RTL mirrors LTR.
// Every problem is named, so one run lists them all. Also CON-126: threads live inside their session (a Threads button).
import { expect, test, type Page } from "@playwright/test";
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

  test(`CON-126 the home lists a main session whose thread works, never the thread (${lang})`, async ({ page }) => {
    await openConsole(page, lang, "/console/");
    const home = page.locator("#home-active");
    await expect(home.locator(`.sess[data-sid="${IDS.idle}"]`)).toBeVisible();  // idle itself, its thread works
    await expect(home.locator(`.sess[data-sid="${IDS.idle}"] .threads-btn`)).toBeVisible();
    for (const th of THREADS(lang)) await expect(home.locator(`.sess[data-sid="${th.id}"]`)).toHaveCount(0);
    await expect(home.locator(".sess .sess-act .icon-btn:not(.threads-btn)")).toHaveCount(0);  // the home has no other action
  });

  for (const width of [375, 1280]) {
    test(`CON-127 the console is aligned: header, list head, session cards, tabs (${lang}, ${width}px)`, async ({ page }) => {
      await openConsole(page, lang, "/console/#sessions", width);
      await expect(page.locator("#sessions .sess").first()).toBeVisible();
      expect(await problems(page, {
        rows: width < 800 ? ["#sessions > .sess, #sessions > .sec-head"] : ["#sessions > .sec-head", "nav.tabs > button"],  // CON-154: a dock on a computer
        groups: [
          { sel: "#sessions > button.sec-head:first-of-type > *" },  // CON-129: chevron, title and count on one line
          { sel: ".top > .anchor:not([hidden]) > button, .top > button" },
          { sel: width < 480 ? ".list-head > :not(#search, .search-wrap)" : ".list-head > *" },  // CON-156: a phone gives Search its own row
          { sel: ".list-head > .icon-btn", same: true, gaps: true },
          { sel: "#sess-filters > .segment", same: true, gaps: true },  // CON-165: the filters, one line, one size
          ...(width < 800 ? [{ sel: ".tabs > button", same: true }] : []),  // CON-154: the bottom bar on a phone
        ],
        acts: [["#sessions > .sess", ".sess-act .icon-btn"]],
      })).toEqual([]);
    });
  }

  test(`CON-127 the console home and a chat bar are aligned (${lang})`, async ({ page }) => {
    await openConsole(page, lang, "/console/");
    await expect(page.locator("#home-active .sess").first()).toBeVisible();
    expect(await problems(page, {
      rows: ["#home-active > .sess"],
      groups: [{ sel: ".top > .anchor:not([hidden]) > button, .top > button" }],
      acts: [["#home-active > .sess", ".sess-act .icon-btn"]],
    })).toEqual([]);
  });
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
    await page.locator("#btn-threads").click();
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
        { sel: ".composer-tools .icon-btn, .composer-tools .send-btn, #chat-model, #btn-ctx" },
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
    });
  }
}

/* ---- CON-129: sessions grouped by the app that made them; every section folds and stays folded ---- */
const MORE = (lang: Lang) => ["b31290a1", "b31290a2", "b31290a3"].map((p, i) => ({
  ...sessions(lang)[4], limited: false, id: p + "-bbbb-cccc-dddd-eeeeeeeeeeee", origin: "external", source: i < 2 ? "app:ArcaneBot" : "other",
  title: `Unattended MR 829${i} review`, last_activity: FIXED_NOW - 4000 - i }));
for (const lang of ["en", "fa"] as const) {
  test(`CON-129 sessions are grouped by app and every section folds (${lang})`, async ({ page }) => {
    const fa = lang === "fa";
    await openConsole(page, lang, "/console/#sessions", 1280, MORE(lang));
    const heads = page.locator("#sessions > .sec-head");
    await expect(heads.first()).toBeVisible();
    const titles = (await heads.locator(".sec-title").allTextContents()).map((x) => x.trim());
    const want = fa ? ["سشن‌های کنسول", "ArcaneBot", "سایر"] : ["Console sessions", "ArcaneBot", "Others"];
    expect(titles.filter((x) => want.includes(x))).toEqual(want);  // console's own first, then the app, Others last
    expect(titles.at(-1)).toBe(fa ? "بیرون از دسترس (فقط مشاهده)" : "Out of access (view only)");
    const app = () => page.locator('#sessions > .sec-head[data-sec="src:app:ArcaneBot"]');
    await expect(app()).toHaveAttribute("aria-expanded", "true");
    await expect(app().locator(".sec-count")).toHaveText(fa ? "(۲)" : "(2)");  // page digits
    const mr = page.locator("#sessions .sess", { hasText: "Unattended MR 8290 review" });
    await expect(mr).toBeVisible();
    await app().click();
    await expect(app()).toHaveAttribute("aria-expanded", "false");
    await expect(mr).toHaveCount(0);
    await page.reload();
    await expect(app()).toHaveAttribute("aria-expanded", "false");  // kept in this browser
    await expect(app().locator(".sec-count")).toHaveText(fa ? "(۲)" : "(2)");
    await expect(mr).toHaveCount(0);
    await expect(page.locator("#sessions .sess", { hasText: "Unattended MR 8292 review" })).toBeVisible();  // Others stays open
    await app().click();
    await expect(mr).toBeVisible();
    expect(await problems(page, { groups: [{ sel: '#sessions > .sec-head[data-sec="src:app:ArcaneBot"] > *' }] })).toEqual([]);
  });
}

/** CON-189: the words of every visible text button sit in its middle, top to bottom (the owner saw labels stuck to the top). */
async function offCentre(page: Page) {
  return page.evaluate(() => {
    const out: string[] = [];
    for (const b of document.querySelectorAll<HTMLElement>("button.button, a.button, .tabs > button")) {
      const r = b.getBoundingClientRect();
      if (!r.width || !r.height || getComputedStyle(b).visibility === "hidden") continue;
      const walker = document.createTreeWalker(b, NodeFilter.SHOW_TEXT);
      let top = Infinity, bottom = -Infinity, node: Node | null;
      const lines = new Set<number>();
      while ((node = walker.nextNode())) {
        const parent = node.parentElement;
        if (!node.textContent?.trim() || !parent?.offsetParent || getComputedStyle(parent).position === "absolute") continue;  // a count on the corner
        const range = document.createRange(); range.selectNodeContents(node);
        for (const t of range.getClientRects()) if (t.height) { top = Math.min(top, t.top); bottom = Math.max(bottom, t.bottom); lines.add(Math.round(t.top / 4)); }
      }
      if (top === Infinity || lines.size > 1) continue;  // a row with a title and a note is a list row, not a one-line button
      for (const svg of b.querySelectorAll("svg")) {  // an icon over the words (the menu) is part of the content
        const t = svg.getBoundingClientRect();
        if (t.height) { top = Math.min(top, t.top); bottom = Math.max(bottom, t.bottom); }
      }
      const d = (top + bottom) / 2 - (r.top + r.bottom) / 2;
      if (Math.abs(d) > 1.5) out.push(`${b.textContent?.trim().slice(0, 30)}: ${d.toFixed(1)}px off the middle`);
    }
    return out;
  });
}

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
