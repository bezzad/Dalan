import { test, expect } from "@playwright/test";

// CLI-40, CLI-173: verify that the browser decodes the approved asset, not just its markup.
for (const lang of ["en", "fa"] as const) {
  for (const theme of ["light", "dark"] as const) {
    test(`CLI-40 local 404 picture, ${lang}/${theme}`, async ({ page, context }) => {
      await context.addCookies([{ name: "guest", value: "1", url: "http://localhost:4173" }]);
      await page.addInitScript(({ lang, theme }) => {
        localStorage.setItem("dalan.lang", lang);
        localStorage.setItem("dalan.theme", theme);
        localStorage.setItem("dalan.consent", "required");
      }, { lang, theme });
      await page.setViewportSize({ width: 320, height: 740 });
      await page.emulateMedia({ colorScheme: theme, reducedMotion: "reduce" });
      await page.goto("/missing-page");
      const section = page.locator(".not-found");
      const image = section.locator("img.tunnel");
      await expect(image).toBeVisible();
      await expect(image).toHaveAttribute("src", "/dalan-tunnel.webp");
      await expect(image).toHaveAttribute("alt", lang === "fa" ? "۴۰۴" : "404");
      await expect.poll(() => image.evaluate(node => (node as HTMLImageElement).naturalWidth)).toBe(773);
      await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
      await expect.poll(() => section.locator(".tunnel-art").evaluate(node => getComputedStyle(node, "::after").animationName)).toBe("none");
      await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
      await section.locator("button.primary").click();
      await expect(page).toHaveURL(/\/$/);
    });
  }
}

test("CLI-173 an unknown bot uses the same local artwork and home action", async ({ page }) => {
  await page.addInitScript(() => {
    localStorage.setItem("dalan.lang", "en");
    localStorage.setItem("dalan.consent", "required");
  });
  await page.goto("/@missing");
  const section = page.locator(".not-found");
  const image = section.locator("img.tunnel");
  await expect(image).toBeVisible();
  await expect(image).toHaveAttribute("src", "/dalan-tunnel.webp");
  await expect.poll(() => image.evaluate(node => (node as HTMLImageElement).naturalWidth)).toBe(773);
  await expect(section).toContainText("No bot with this name was found.");
  await expect(page.locator(".messages")).toHaveCount(0);
  await section.locator("button.primary").click();
  await expect(page).toHaveURL(/\/$/);
});
