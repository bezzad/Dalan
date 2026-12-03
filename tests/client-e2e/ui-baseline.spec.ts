import { test, expect } from "@playwright/test";

// Opt-in capture of the unmodified production client with synthetic API fixtures.
// This is a baseline, not a visual regression assertion.
const enabled = process.env.DALAN_CAPTURE_UI === "1";
const cases = [
  { name: "home", path: "/", ready: ".hero", cookies: {} },
  { name: "faq", path: "/faq", ready: "main", cookies: {} },
  { name: "bot-guide", path: "/guide/bot", ready: "ol.flow", cookies: { full: "1" } },
  { name: "site-guide", path: "/guide/site", ready: "ol.flow", cookies: { full: "1" } },
  { name: "console-guide", path: "/guide/console", ready: ".console-have", cookies: { full: "1", console: "on" } },
  { name: "domain-guide", path: "/guide/domain?site=mysite&domain=www.example.ir", ready: ".waiting", cookies: { full: "1", dom: "waiting" } },
  { name: "dashboard-apps", path: "/dashboard/apps", ready: "main", cookies: { full: "1" } },
  { name: "dashboard-bots", path: "/dashboard/bots", ready: "main", cookies: { full: "1" } },
  { name: "login", path: "/dashboard/profile", ready: ".login .card", cookies: { guest: "1" } },
];
for (const lang of ["en", "fa"]) for (const theme of ["light", "dark"]) for (const entry of cases) {
  test(`UI baseline ${entry.name} ${lang} ${theme}`, async ({ page }, info) => {
    test.skip(!enabled, "Capture is opt-in in ui-test");
    await page.addInitScript(({ lang, theme }) => {
      localStorage.setItem("dalan.lang", lang);
      localStorage.setItem("dalan.theme", theme);
    }, { lang, theme });
    await page.context().addCookies(Object.entries(entry.cookies).map(([name, value]) => ({ name, value: String(value), url: "http://localhost:4173" })));
    await page.emulateMedia({ colorScheme: theme as "light" | "dark", reducedMotion: "reduce" });
    const response = await page.goto(entry.path);
    expect(response?.ok()).toBe(true);
    await expect(page.locator(entry.ready).first()).toBeVisible();
    await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
    await page.evaluate(() => document.fonts.ready);
    await page.waitForTimeout(500);
    const path = info.outputPath("baseline.png");
    await page.screenshot({ path, fullPage: true, animations: "disabled", caret: "hide" });
    await info.attach("baseline", { path, contentType: "image/png" });
    await info.attach("layout", { contentType: "application/json", body: JSON.stringify(await page.evaluate(() => ({
      url: location.pathname, direction: document.documentElement.dir, width: innerWidth,
      height: innerHeight, scrollWidth: document.documentElement.scrollWidth,
    }))) });
  });
}
