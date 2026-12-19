// Rule: CLI-192
import { expect, test } from "@playwright/test";
import { builtFixture as item } from "./built-fixture";

// The app's service worker answers the JSON itself, past page.route.
test.use({ serviceWorkers: "block" });

test("CLI-192 a showcase with no published apps only lists bots", async ({ page }) => {
  await page.route("**/built-with-dalan.json", route => route.fulfill({ json: [{ ...item, published: false }] }));
  const response = page.waitForResponse("**/built-with-dalan.json");
  await page.goto("/showcase");
  await response;
  await expect(page.locator(".showcase li").first()).toBeVisible();
  await expect(page.locator(".built")).toHaveCount(0);
});

for (const lang of ["en", "fa"] as const) {
  for (const theme of ["light", "dark"] as const) {
    test(`CLI-192 only published apps with a local logo, linked to a guide section (${lang}, ${theme})`, async ({ page }) => {
      await page.setViewportSize({ width: 320, height: 740 });
      await page.addInitScript(({ lang, theme }) => {
        localStorage.setItem("dalan.lang", lang);
        localStorage.setItem("dalan.theme", theme);
        localStorage.setItem("dalan.consent", "required");
      }, { lang, theme });
      await page.route("**/built-with-dalan.json", route => route.fulfill({ json: [
        { ...item, name: "Draft", published: false }, { ...item, logo: "//other.example/icon" }, item,
      ] }));
      await page.goto("/showcase");
      const cards = page.locator(".built article");
      await expect(cards).toHaveCount(1);
      for (const word of [item.name, ...Object.values(item[lang]), item.account, item.method]) await expect(cards).toContainText(word);
      await expect(cards.locator("img")).toHaveAttribute("src", item.logo);
      const site = cards.locator("a.button.out");
      await expect(site).toHaveAttribute("href", "https://" + item.host);
      await expect(site).toHaveAttribute("target", "_blank");
      await expect(site).toHaveAttribute("rel", "noopener noreferrer");
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
      const docs = cards.locator("a.button:not(.out)");
      await expect(docs).toHaveAttribute("href", "/guide/login#policies");
      await docs.click();
      await expect(page.locator("#policies")).toBeInViewport();
    });
  }
}
