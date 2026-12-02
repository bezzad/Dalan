// Rules: CLI-72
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
}
