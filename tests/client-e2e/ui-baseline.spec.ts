import { test, expect } from "@playwright/test";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";

// CLI-175: same fixture data, browser revisions, locale and viewport for the before and after runs.
const capture = process.env.DALAN_UI_CAPTURE;
const source = process.env.DALAN_UI_REVISION ?? "working-tree";
type Example = { name: string; path: string; ready: string; cookies?: Record<string, string>; tab?: string; status?: number; compact?: boolean; gate?: boolean; action?: "menu" | "focus" | "dialog" | "docs"; phoneOnly?: boolean };

const publicPages = ([
  { name: "home-menu", path: "/", ready: "nav.sheet", action: "menu", phoneOnly: true },
  { name: "home", path: "/", ready: ".hero", compact: true },
  ...["showcase", "guide", "faq", "about", "contact", "privacy", "changelog", "privacy-preferences", "verify-email", "revoke"]
    .map(name => ({ name, path: `/${name}`, ready: "main" })),
  { name: "404", path: "/missing-page", ready: ".not-found", status: 404, compact: true },
  { name: "missing-bot", path: "/@missing", ready: ".not-found", cookies: { guest: "0" } },
] satisfies Example[]).map(example => ({ cookies: { guest: "1" }, ...example }));

const cases: Example[] = [
  ...publicPages,
  { name: "bot-guide", path: "/guide/bot", ready: "ol.flow", cookies: { full: "1" } },
  { name: "site-guide", path: "/guide/site", ready: "ol.flow", cookies: { full: "1" } },
  { name: "console-guide-online", path: "/guide/console", ready: ".console-have", cookies: { full: "1", console: "on" } },
  { name: "console-guide-offline", path: "/guide/console", ready: ".console-have", cookies: { full: "1", console: "off" } },
  { name: "console-guide-missing", path: "/guide/console", ready: "ol.flow", cookies: { full: "1" } },
  ...["waiting", "active", "failed"].map(state => ({ name: `domain-${state}`, path: "/guide/domain?site=mysite&domain=www.example.ir", ready: "main", cookies: { full: "1", dom: state } })),
  { name: "login-guide", path: "/guide/login", ready: "ol.stepper" },
  { name: "login", path: "/dashboard/profile", ready: ".login .card", cookies: { guest: "1" }, compact: true },
  { name: "login-focus", path: "/dashboard/profile", ready: ".login .card", cookies: { guest: "1" }, action: "focus" },
  { name: "login-error", path: "/?login_error=rate_limited", ready: ".login .error", cookies: { guest: "1" } },
  { name: "authorize", path: "/oauth/authorize", ready: ".consent-page h1" },
  { name: "chat-offline", path: "/@mofidbot", ready: ".offline-bar", cookies: { bot: "offline" } },
  { name: "chat", path: "/@mofidbot", ready: ".messages", compact: true },
  ...["chats", "apps", "apps/mysite", "bots", "bots/new", "bots/mofidbot", "profile", "security", "inbox", "notifications", "preferences", "keys"]
    .map(page => ({ name: `dashboard-${page.replaceAll("/", "-")}`, path: `/dashboard/${page}`, ready: "main.dashboard .page", cookies: { full: "1" }, compact: page === "apps" })),
  { name: "dashboard-apps-docs", path: "/dashboard/apps", ready: "details.docs[open] .panel", cookies: { full: "1" }, action: "docs" },
  { name: "member-apps", path: "/dashboard/apps", ready: "main.dashboard .page", cookies: { persona: "member" } },
  ...["", "/requests", "/users", "/users/1", "/bots", "/bots/4", "/messages", "/settings", "/access", "/audit", "/backup"]
    .map(page => ({ name: `admin${page.replaceAll("/", "-")}`, path: `/dashboard/admin${page}`, ready: "main.dashboard .page", cookies: { persona: "admin" }, compact: page === "/users" })),
  { name: "admin-needs-2fa", path: "/dashboard/admin", ready: "main.dashboard .page", cookies: { persona: "admin-no-totp" } },
  { name: "admin-denied", path: "/dashboard/admin", ready: "main.dashboard .page", cookies: { persona: "member" } },
  ...["chat", "term", "sessions", "settings"].map(tab => ({
    name: `console-${tab}`, path: "/console/", ready: `#view-${tab}`, tab, compact: tab === "chat",
  })),
  ...["passkey-login", "passkey-register", "site-offline", "site-missing"].map(name => ({
    name, path: `/ui-gate/${name}`, ready: "main", gate: true, compact: true,
    status: name === "site-offline" ? 502 : name === "site-missing" ? 404 : 200,
  })),
  { name: "gallery-dialog", path: "/design-system", ready: "dialog.ask[open]", action: "dialog" },
  { name: "gallery", path: "/design-system", ready: ".design-system", compact: true },
];

test.describe.configure({ mode: "parallel" });

for (const lang of ["en", "fa"]) for (const theme of ["light", "dark"] as const) for (const entry of cases) {
  test(`${entry.name} ${lang} ${theme}`, async ({ page, context }, info) => {
    test.skip(!capture, "Visual captures run with playwright.visual.config.ts");
    test.skip(!!process.env.DALAN_UI_SOURCE && entry.name.startsWith("gallery"), "New route has no before image");
    test.skip(!!process.env.DALAN_UI_SMOKE && !entry.compact, "Representative visual capture");
    test.skip(entry.phoneOnly && !info.project.name.endsWith("-mobile"), "Mobile navigation");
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
    if (entry.tab && entry.tab !== "chat") await page.locator(entry.tab === "settings" ? "#btn-settings" : `[data-view="${entry.tab}"]`).click();
    if (entry.action === "menu") await page.locator("button.burger").click();
    if (entry.action === "focus") await page.locator(".login input").first().focus();
    if (entry.action === "docs") await page.locator("details.docs summary").click();
    if (entry.action === "dialog") await page.getByRole("button", { name: lang === "en" ? "Open dialogue" : "باز کردن پنجره" }).click();
    await expect(page.locator(entry.ready).first()).toBeVisible();
    if (!entry.gate) await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
    // The old standalone gates defaulted to Persian when presenting bilingual content.
    if (!entry.gate || !process.env.DALAN_UI_SOURCE || entry.name === "site-missing") {
      await expect(page.locator("html")).toHaveAttribute("dir", lang === "en" ? "ltr" : "rtl");
    }
    await page.evaluate(async () => { await document.fonts.ready; });
    const layout = await page.evaluate(() => ({
      url: location.pathname, direction: document.documentElement.dir, width: innerWidth, height: innerHeight,
      scrollWidth: document.documentElement.scrollWidth,
    }));
    const directory = join(capture!, info.project.name);
    await mkdir(directory, { recursive: true });
    const key = `${entry.name}-${lang}-${theme}`;
    const path = join(directory, `${key}.png`);
    await page.screenshot({ path, fullPage: info.project.name.endsWith("-desktop") && entry.name !== "changelog"
      && !(entry.name === "home" && info.project.name.startsWith("webkit")), animations: "disabled", caret: "hide" });
    await writeFile(join(directory, `${key}.json`), JSON.stringify({ fixture: true, source, theme, lang, ...layout }));
  });
}
