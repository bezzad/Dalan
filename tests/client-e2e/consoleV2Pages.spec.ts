// Rules: CON-244, CON-245, CON-246
// m235 sections L, O, Q, R: Token history filter rows, Devices and Language without extra text, the Console hero and its buttons.
import { expect, test, type Page } from "@playwright/test";

const seed = (page: Page, lang: string, theme: string) =>
  page.addInitScript(([l, th]) => { localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", th); }, [lang, theme]);

for (const [lang, theme] of [["en", "light"], ["fa", "dark"]] as const) {
  test(`CON-244 token history filters are three labelled chip rows (${lang}, ${theme})`, async ({ page }) => {
    await seed(page, lang, theme);
    const now = Math.floor(Date.now() / 1000);
    const sources = [{ source: "console", processed: 60_000, sessions: 2 }, { source: "cli", processed: 10_000, sessions: 1 }];
    await page.route("**/console/api/usage/history*", route => route.fulfill({ json: { days: 30, engine: "all", source: "all", from: now - 30 * 86400, sources,
      total: { input: 1, cache_read: 69_997, cache_write: 1, output: 1, processed: 70_000, sessions: 3 },
      engines: [{ engine: "claude", input: 1, cache_read: 69_997, cache_write: 1, output: 1, processed: 70_000, sessions: 3 }],
      models: [{ model: "claude-opus-5-5", engine: "claude", input: 1, cache_read: 69_997, cache_write: 1, output: 1, processed: 70_000 }],
      series: Array.from({ length: 30 }, (_, i) => ({ at: now - (30 - i) * 86400, claude: 1000, codex: 0 })),
      by_day: [{ day: "2026-12-09", claude: 70_000, codex: 0, processed: 70_000 }] } }));
    await page.goto("/console/#settings/tokens");
    const rows = page.locator("#card-tokens .hist-tools .hist-row");
    await expect(rows).toHaveCount(3);
    for (let i = 0; i < 3; i++) {
      await expect(rows.nth(i).locator(".hist-row-label")).not.toBeEmpty();
      await expect(rows.nth(i).locator(".hist-seg")).toHaveCount(1);
    }
    const text = await page.locator("#card-tokens").innerText();
    expect(text).not.toMatch(/\b(null|undefined|NaN)\b/);
  });

  test(`CON-245 devices and language carry no extra text (${lang}, ${theme})`, async ({ page }) => {
    await seed(page, lang, theme);
    await page.goto("/console/#settings/devices");
    await expect(page.locator("#card-devices")).toBeVisible();
    await expect(page.locator("#card-devices")).not.toContainText(lang === "en" ? "The devices that can open this console." : "دستگاه‌هایی که می‌توانند این کنسول را باز کنند.");
    await page.goto("/console/#settings/language");
    await expect(page.locator("#card-language")).toBeVisible();
    await expect(page.locator("#card-language .set-foot-note")).toHaveCount(0);
    await expect(page.locator("#card-language .set-toggle svg")).toHaveCount(0);  // the dictation row has no icon
    const heads = page.locator("#card-language .set-sec-head h3");
    await expect(heads.nth(0)).toHaveText(lang === "en" ? "Interface language" : "زبان رابط کاربری");
    await expect(heads.nth(1)).toHaveText(lang === "en" ? "Dictation" : "ورودی صوتی");
  });

  test(`CON-246 the console hero and its maintenance buttons (${lang}, ${theme})`, async ({ page }) => {
    await seed(page, lang, theme);
    await page.goto("/console/#settings/console");
    await expect(page.locator("#card-console .con-hero h3")).toHaveText("Dalan Console v2");
    await expect(page.locator("#btn-restart svg")).toHaveCount(1);
    await expect(page.locator("#btn-hard svg")).toHaveCount(1);
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  });
}
