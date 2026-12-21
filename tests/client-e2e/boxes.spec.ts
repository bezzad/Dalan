// Rules: CLI-174, CLI-195
// In a real browser (a computer and an iPhone), both languages: every box that warns, explains or shows a live status keeps at
// least 5px from everything around it (never touching a step number or another box), and its button is small and outside
// the sentence (docs/UI.md "Note and status boxes").
import { expect, test, type Page } from "@playwright/test";

const origin = "http://localhost:4173";
/** The note and status boxes of docs/UI.md. A new kind of box goes here. */
const boxes = ".waiting, .console-have, .card.problems, .note-box";
const minGap = 5;

/** CLI-195: My consoles with an unlocked console. */
const consoleSites = { domain: "localhost", scheme: "http", tunnel_url: "", sites: [
  { id: 3, name: "terminal", url: "http://terminal.localhost", online: true, login_mode: "passkey", locked: false },
  { id: 4, name: "laptop", url: "http://laptop.localhost", online: false, login_mode: "passkey", locked: true }] };

const pages: { name: string; path: string; cookies: Record<string, string>; ready: string; sites?: boolean }[] = [
  { name: "my consoles, an unlocked console", path: "/dashboard/consoles", cookies: { full: "1" }, ready: ".note-box .command-line", sites: true },
  { name: "console guide, a console that is on", path: "/guide/console", cookies: { full: "1", console: "on" }, ready: ".console-have button.primary" },
  { name: "console guide, a console that is off", path: "/guide/console", cookies: { full: "1", console: "off" }, ready: ".console-have" },
  { name: "console guide, no console", path: "/guide/console", cookies: { full: "1" }, ready: "ol.flow .waiting" },
  { name: "bot guide", path: "/guide/bot", cookies: { full: "1" }, ready: "ol.flow" },
  { name: "site guide", path: "/guide/site", cookies: { full: "1" }, ready: "ol.flow" },
  { name: "domain guide", path: "/guide/domain?site=mysite&domain=www.example.ir", cookies: { full: "1", dom: "waiting" }, ready: ".waiting" },
];

async function open(page: Page, path: string, lang: "en" | "fa", cookies: Record<string, string>): Promise<void> {
  await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
  await page.context().addCookies(Object.entries(cookies).map(([name, value]) => ({ name, value, url: origin })));
  await page.goto(path);
}

/** Every box closer than `gap` px to an element that is neither inside it nor around it (fixed parts like the header are left out). */
const tooClose = (page: Page) => page.evaluate(([selector, gap]) => {
  const all = [...document.body.querySelectorAll<HTMLElement>("*")];
  const floating = all.filter(element => ["fixed", "sticky"].includes(getComputedStyle(element).position));
  const seen = (element: Element) => {
    const r = element.getBoundingClientRect();
    return r.width > 1 && r.height > 1 && getComputedStyle(element).visibility !== "hidden";
  };
  const label = (element: Element) => `${element.tagName.toLowerCase()}.${[...element.classList].join(".")} "${(element.textContent ?? "").trim().slice(0, 30)}"`;
  const found: string[] = [];
  for (const box of document.querySelectorAll(selector)) {
    if (!seen(box) || floating.some(each => each.contains(box))) continue;
    const b = box.getBoundingClientRect();
    for (const other of all) {
      if (other.contains(box) || box.contains(other) || !seen(other) || other.closest("details:not([open]) > :not(summary)") || floating.some(each => each.contains(other))) continue;
      const o = other.getBoundingClientRect();
      const dx = Math.max(o.left - b.right, b.left - o.right), dy = Math.max(o.top - b.bottom, b.top - o.bottom);
      if (dx < gap && dy < gap) found.push(`${label(box)} is ${Math.round(Math.max(dx, dy))}px from ${label(other)}`);
    }
  }
  return found;
}, [boxes, minGap] as const);

for (const lang of ["en", "fa"] as const) {
  for (const each of pages) {
    test(`CLI-174 note and status boxes keep ${minGap}px around them: ${each.name} (${lang})`, async ({ page }) => {
      if (each.sites) await page.route("**/api/sites", route => route.fulfill({ json: consoleSites }));
      await open(page, each.path, lang, each.cookies);
      await expect(page.locator(each.ready).first()).toBeVisible();
      await page.waitForTimeout(300); // the live boxes ask once
      expect(await tooClose(page)).toEqual([]);
    });
  }

  test(`CLI-174 Open console is a small button after the sentence, not inside it (${lang})`, async ({ page }) => {
    await open(page, "/guide/console", lang, { full: "1", console: "on" });
    const have = page.locator(".console-have");
    const button = have.locator("button.primary");
    await expect(button).toBeVisible();
    await expect(have.locator(".ready-text button")).toHaveCount(0);
    expect((await button.boundingBox())!.height).toBeLessThanOrEqual(32);
    // The sentence is whole: the name and "on now", never the bare "is online." of the live box.
    await expect(have.locator(".ready-text")).toContainText(lang === "en" ? "It is on now." : "الان روشن است.");
    // On a phone the button goes under the sentence; on a computer it sits at the end side; never over the text.
    const text = (await have.locator(".ready-text").boundingBox())!, b = (await button.boundingBox())!;
    const apart = b.y >= text.y + text.height || (lang === "en" ? b.x >= text.x + text.width : b.x + b.width <= text.x);
    expect(apart).toBe(true);
  });
}
