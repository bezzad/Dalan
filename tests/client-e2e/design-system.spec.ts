import { expect, test } from "@playwright/test";

test("CLI-176 development gallery uses the app controls without business requests", async ({ page }) => {
  const calls: string[] = [];
  page.on("request", request => {
    const path = new URL(request.url()).pathname;
    if (path.startsWith("/api/")) calls.push(path);
  });
  const response = await page.goto("/design-system");
  expect(response?.headers()["cache-control"]).toBe("no-store");
  await expect(page.locator("main.design-system")).toBeVisible();
  await expect(page.locator(".icon-sample")).toHaveCount(4);
  // CLI-229, CLI-234: the text's colour, a logo, no colour and alone; the broken one is its text.
  await expect(page.locator(".inline .button-icon")).toHaveCount(4);
  await expect(page.locator(".inline button").last()).toHaveText(/Broken icon|آیکن خراب/);
  const originalTheme = await page.locator("html").getAttribute("data-theme");
  await page.locator("header button.theme").click();
  await expect(page.locator("html")).toHaveAttribute("data-theme", originalTheme === "light" ? "dark" : "light");
  await page.locator("header button.lang").click();
  await expect(page.locator("html")).toHaveAttribute("dir", "ltr");
  await page.getByRole("button", { name: "Open dialogue" }).click();
  const dialog = page.getByRole("alertdialog", { name: "Remove this example?" });
  await expect(dialog.getByRole("button", { name: "Cancel" })).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(dialog).toHaveCount(0);
  expect(calls).toEqual([]);
});

test("CLI-71 plain control borders meet 3:1 against both backgrounds in both themes", async ({ page }) => {
  const contrast = (a: string, b: string) => {
    const luminance = (rgb: string) => {
      const channels = rgb.match(/\d+/g)!.map(channel => Number(channel) / 255);
      return channels.reduce((sum, channel, index) =>
        sum + [0.2126, 0.7152, 0.0722][index]! * (channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4), 0);
    };
    const [high, low] = [luminance(a), luminance(b)].sort((x, y) => y - x);
    return (high! + 0.05) / (low! + 0.05);
  };

  await page.goto("/");
  for (const scheme of ["light", "dark"] as const) {
    await page.emulateMedia({ colorScheme: scheme });
    for (const explicit of [true, false]) {
      const [edge, surface, bg, line] = await page.evaluate(({ scheme, explicit }) => {
        const root = document.documentElement;
        if (explicit) root.dataset.theme = scheme;
        else delete root.dataset.theme;
        const swatch = document.createElement("span");
        document.body.append(swatch);
        const colors = ["--control-line", "--surface", "--bg", "--line"].map(token => {
          swatch.style.color = `var(${token})`;
          return getComputedStyle(swatch).color;
        });
        swatch.remove();
        return colors;
      }, { scheme, explicit });
      expect(contrast(edge!, surface!)).toBeGreaterThanOrEqual(3);
      expect(contrast(edge!, bg!)).toBeGreaterThanOrEqual(3);
      expect(edge).not.toEqual(line);
    }
  }
});

test("CLI-176 the service worker never serves the gallery offline", async ({ page, context }) => {
  await page.goto("/");
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await page.goto("/design-system");
  await expect(page.locator("main.design-system")).toBeVisible();
  await expect(page.locator(".icon-sample")).toHaveCount(4);
  await context.setOffline(true);
  await expect(page.goto("/design-system")).rejects.toThrow();
});

for (const viewport of [{ width: 320, height: 740 }, { width: 360, height: 740 }, { width: 740, height: 360 }]) {
  test(`CLI-175 dashboard and gallery fit ${viewport.width}×${viewport.height} in both directions`, async ({ page }) => {
    await page.setViewportSize(viewport);
    await page.context().addCookies([{ name: "persona", value: "admin", url: "http://localhost:4173" }]);
    await page.goto("/");
    for (const lang of ["en", "fa"]) {
      await page.evaluate(lang => {
        localStorage.setItem("dalan.lang", lang);
        localStorage.setItem("dalan.consent", "required");
      }, lang);
      for (const [path, ready] of [["/dashboard/admin/users", "table.admin-table"],
        ["/dashboard/preferences", ".radio-card"], ["/design-system", ".gallery-body"]]) {
        await page.goto(path!);
        const area = page.locator(ready!).first();
        await expect(area).toBeVisible();
        await expect(page.locator("html")).toHaveAttribute("dir", lang === "en" ? "ltr" : "rtl");
        const layout = await page.evaluate(() => ({
          viewport: document.documentElement.clientWidth, document: document.documentElement.scrollWidth,
          page: document.querySelector("main")?.scrollWidth,
        }));
        expect(layout.document).toBeLessThanOrEqual(layout.viewport);
        expect(layout.page).toBeLessThanOrEqual(layout.viewport);
      }
    }
  });
}
