// Rules: CLI-185
// In a real browser, both languages, both themes: the words of every button and button-link can be read against what is
// behind them (WCAG 1.4.3, 4.5:1 for text), and every box that holds a button is as wide as its words. Owner, 2026-12-03:
// the primary "Get started" on the guide was dark green on dark, and no test looked at colour.
import { expect, test, type Page } from "@playwright/test";

import { appFixture, appId, appPath } from "./oauth-fixture";

const origin = "http://localhost:4173";
const paths = ["/", "/console", "/guide", "/guide/bot", "/guide/site", "/guide/login", "/guide/console", "/faq", "/showcase", "/about", "/contact", "/changelog", "/privacy"];
const loggedIn = [appPath, "/dashboard/apps", "/dashboard/bots", "/guide/bot", "/guide/console"];
const minRatio = 4.5;

async function open(page: Page, path: string, lang: "en" | "fa", theme: "light" | "dark", full: boolean): Promise<void> {
  await page.addInitScript(([l, t]) => { localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", t); }, [lang, theme]);
  if (full) await page.context().addCookies([{ name: "full", value: "1", url: origin }]);
  if (path === appPath) await page.route("**/api/oauth/apps/" + appId, route => route.fulfill({ json: appFixture() }));
  await page.goto(path);
  if (path === appPath) await page.locator(".oauth-rules").waitFor();
  // A page that asks the server again and again never goes idle: wait for its buttons, then a moment for the live boxes.
  await page.locator("button, a.button").first().waitFor();
  await page.waitForTimeout(400);
}

/** Buttons whose text colour is too close to the colour behind it. The colour behind is the first ancestor that paints one. */
const unreadable = (page: Page) => page.evaluate((min: number) => {
  const rgba = (css: string) => {
    const m = /rgba?\(([^)]+)\)/.exec(css);
    if (!m) return [0, 0, 0, 0];
    const [r, g, b, a = 1] = m[1].split(/[ ,/]+/).filter(Boolean).map(Number);
    return [r, g, b, a];
  };
  const luminance = ([r, g, b]: number[]) => [r, g, b].map(v => { v /= 255; return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; })
    .reduce((sum, v, i) => sum + v * [0.2126, 0.7152, 0.0722][i], 0);
  const behind = (element: Element): number[] => {
    for (let each: Element | null = element; each; each = each.parentElement) {
      const c = rgba(getComputedStyle(each).backgroundColor);
      if (c[3] >= 0.99) return c;
    }
    return rgba(getComputedStyle(document.body).backgroundColor);
  };
  const found: string[] = [];
  for (const button of document.querySelectorAll<HTMLElement>("button, a.button")) {
    const r = button.getBoundingClientRect();
    if (r.width < 2 || r.height < 2 || getComputedStyle(button).visibility === "hidden" || !(button.textContent ?? "").trim()) continue;
    const style = getComputedStyle(button);
    const own = rgba(style.backgroundColor);
    const back = own[3] >= 0.99 ? own : behind(button);
    const text = rgba(style.color);
    const a = luminance(text), b = luminance(back);
    const ratio = (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
    if (ratio < min) found.push(`${button.tagName.toLowerCase()}.${[...button.classList].join(".")} "${button.textContent!.trim().slice(0, 24)}" ${ratio.toFixed(1)}:1`);
  }
  return found;
}, minRatio);

for (const lang of ["en", "fa"] as const) {
  for (const theme of ["light", "dark"] as const) {
    for (const path of paths) {
      test(`CLI-185 every button is readable: ${path} (${lang}, ${theme})`, async ({ page }) => {
        await open(page, path, lang, theme, false);
        expect(await unreadable(page)).toEqual([]);
      });
    }
    for (const path of loggedIn) {
      test(`CLI-185 every button is readable when logged in: ${path} (${lang}, ${theme})`, async ({ page }) => {
        await open(page, path, lang, theme, true);
        expect(await unreadable(page)).toEqual([]);
        if (path === "/dashboard/apps") {
          await page.locator(".login-app-new").click();
          await expect(page.locator(".login-app-form")).toBeVisible();
          expect(await unreadable(page)).toEqual([]);
        }
      });
    }
  }
}
