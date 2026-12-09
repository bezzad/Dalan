// Rules: CLI-72, CLI-73
// In a real browser: the line under the footer columns shows the running version, in both languages, on desktop and
// on a phone. The version comes from /api/public/settings (the test server answers v1.2.3).
import { expect, test } from "@playwright/test";

for (const lang of ["en", "fa"] as const) {
  for (const size of [{ name: "desktop", width: 1280, height: 800 }, { name: "mobile", width: 390, height: 800 }]) {
    test(`CLI-72 the footer shows the version (${lang}, ${size.name})`, async ({ page }) => {
      await page.setViewportSize({ width: size.width, height: size.height });
      await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
      await page.goto("/");
      const line = page.locator("footer.site .copyright");
      await expect(line).toContainText(lang === "fa" ? "دالان" : "Dalan");
      await expect(line.locator("span[dir=ltr]")).toHaveText("v1.2.3");
    });
  }

  for (const theme of ["light", "dark"] as const) {
    test(`CLI-73 the footer wordmark clears the support button (${lang}, ${theme})`, async ({ page }) => {
      await page.addInitScript(({ lang, theme }) => {
        localStorage.setItem("dalan.lang", lang);
        localStorage.setItem("dalan.theme", theme);
        localStorage.setItem("dalan.consent", "required");
      }, { lang, theme });
      await page.goto("/guide/bot");
      const wordmark = page.locator("footer.site .wordmark");
      const support = page.locator("button.support-launch");
      await expect(wordmark).toHaveText(lang === "fa" ? "دالان" : "Dalan");
      await expect(support).toBeVisible();
      await page.evaluate(() => document.fonts.ready.then(() => undefined));

      for (const viewport of [{ width: 320, height: 740 }, { width: 390, height: 844 },
        { width: 740, height: 360 }, { width: 1280, height: 800 }]) {
        await page.setViewportSize(viewport);
        const text = await wordmark.evaluate(node => {
          const range = document.createRange();
          range.selectNodeContents(node);
          return range.getBoundingClientRect().toJSON() as { left: number; right: number };
        });
        const button = (await support.boundingBox())!;
        const clearance = lang === "fa" ? text.left - (button.x + button.width) : button.x - text.right;
        expect(clearance, `${viewport.width}×${viewport.height}`).toBeGreaterThan(0);
      }
    });
  }
}
