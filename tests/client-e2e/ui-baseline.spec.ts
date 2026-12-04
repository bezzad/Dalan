import { test, expect } from "@playwright/test";
import { existsSync } from "node:fs";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";

// CLI-175: same fixture data, browser revisions, locale and viewport for the before and after runs.
const capture = process.env.DALAN_UI_CAPTURE;
const selected = new Set((process.env.DALAN_UI_CASES ?? "").split(","));
const beforeRoot = process.env.DALAN_UI_SOURCE;
const source = process.env.DALAN_UI_REVISION ?? "working-tree";
type Example = { name: string; path: string; ready: string; cookies?: Record<string, string>; status?: number; gate?: boolean; settings?: boolean; focus?: string };

const cases: Example[] = [
  { name: "home", path: "/", ready: ".hero", cookies: { guest: "1" } },
  { name: "about", path: "/about", ready: ".content article, .content .card", cookies: { guest: "1" } },
  { name: "contact", path: "/contact", ready: "form.contact", cookies: { guest: "1" } },
  { name: "faq", path: "/faq", ready: ".content .card", cookies: { guest: "1" } },
  { name: "privacy", path: "/privacy", ready: ".content .card", cookies: { guest: "1" } },
  { name: "privacy-preferences", path: "/privacy-preferences", ready: ".prefs-item", cookies: { guest: "1" } },
  { name: "404", path: "/missing-page", ready: ".not-found", status: 404, cookies: { guest: "1" } },
  { name: "guide-index", path: "/guide", ready: ".choices article", cookies: { full: "1" } },
  { name: "bot-guide", path: "/guide/bot", ready: "ol.flow", cookies: { full: "1" } },
  { name: "site-guide", path: "/guide/site", ready: "ol.flow", cookies: { full: "1" } },
  { name: "login-guide", path: "/guide/login", ready: "ol.stepper", cookies: { guest: "1" } },
  { name: "login", path: "/dashboard/profile", ready: ".login .card", cookies: { guest: "1" } },
  { name: "authorize", path: "/oauth/authorize", ready: ".consent-page h1" },
  { name: "chat-offline", path: "/@mofidbot", ready: ".offline-bar", cookies: { bot: "offline" } },
  { name: "chat", path: "/@mofidbot", ready: ".messages" },
  { name: "dashboard-apps", path: "/dashboard/apps", ready: ".workspace .card", cookies: { full: "1" } },
  { name: "dashboard-bots", path: "/dashboard/bots", ready: ".bot-list a.line", cookies: { full: "1" } },
  { name: "dashboard-preferences", path: "/dashboard/preferences", ready: ".radio-card" },
  { name: "admin-users", path: "/dashboard/admin/users", ready: "table.admin-table tbody tr", cookies: { persona: "admin" } },
  { name: "admin-backup", path: "/dashboard/admin/backup", ready: "#backup-keep", cookies: { persona: "admin" } },
  { name: "console-chat", path: "/console/", ready: "#home-field button" },
  { name: "console-settings", path: "/console/", ready: "#view-settings", settings: true },
  { name: "console-sessions", path: "/console/#sessions", ready: "#sessions .sess", focus: "#search" },
  ...["passkey-login", "passkey-register", "site-offline", "site-missing"].map(name => ({
    name, path: `/ui-gate/${name}`, ready: "main", gate: true,
    status: name === "site-offline" ? 502 : name === "site-missing" ? 404 : 200,
  })),
  { name: "gallery", path: "/design-system", ready: ".design-system" },
];

for (const name of selected) {
  if (name && !cases.some(example => example.name === name)) throw new Error(`Unknown visual case: ${name}`);
}

test.describe.configure({ mode: "parallel" });

for (const entry of cases.filter(example => selected.has(example.name))) {
  for (const [size, lang, theme] of [["desktop", "en", "light"], ["mobile", "fa", "dark"]] as const) {
    test(`${entry.name} ${lang} ${theme}`, async ({ page, context }, info) => {
      test.skip(!capture, "Set DALAN_UI_CAPTURE to save screenshots");
      test.skip(info.project.name !== `chromium-${size}`, "One locale and theme per viewport");
      test.skip(!!beforeRoot && entry.name.startsWith("gallery") && !existsSync(join(beforeRoot, "client/dist/design-system.js")),
        "New route has no before image");
      test.skip(entry.gate && !process.env.DALAN_UI_GATES, "Build the production gate renderer fixtures");
      await page.clock.setFixedTime(new Date("2026-12-03T17:00:00Z"));
      await page.addInitScript(({ lang, theme }) => {
        localStorage.setItem("dalan.lang", lang);
        localStorage.setItem("dalan.theme", theme);
        localStorage.setItem("dalan.consent", "required");
      }, { lang, theme });
      await context.addCookies(Object.entries(entry.cookies ?? {}).map(([name, value]) => ({ name, value, url: "http://localhost:4173" })));
      await page.emulateMedia({ colorScheme: theme, reducedMotion: "reduce" });
      const response = await page.goto(entry.gate ? `${entry.path}/${lang}` : entry.path);
      expect(response?.status()).toBe(entry.status ?? 200);
      if (entry.settings) await page.locator("#btn-settings").click();
      await expect(page.locator(entry.ready).first()).toBeVisible();
      if (!entry.gate) await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
      // The old standalone gates defaulted to Persian when presenting bilingual content.
      if (!entry.gate || !beforeRoot || existsSync(join(beforeRoot, "ui/tokens.css")) || entry.name === "site-missing") {
        await expect(page.locator("html")).toHaveAttribute("dir", lang === "en" ? "ltr" : "rtl");
      }
      await page.evaluate(async () => { await document.fonts.ready; });
      if (entry.focus) await page.locator(entry.focus).focus();
      if (entry.name === "admin-backup") await page.locator("#backup-keep").scrollIntoViewIfNeeded();
      const layout = await page.evaluate(() => ({
        url: location.pathname, direction: document.documentElement.dir, width: innerWidth, height: innerHeight,
        scrollWidth: document.documentElement.scrollWidth,
      }));
      const directory = join(capture!, info.project.name);
      await mkdir(directory, { recursive: true });
      const key = `${entry.name}-${lang}-${theme}`;
      const path = join(directory, `${key}.png`);
      await page.screenshot({ path, animations: "disabled", caret: "hide" });
      await writeFile(join(directory, `${key}.json`), JSON.stringify({ fixture: true, source, theme, lang, ...layout }));
    });
  }
}
