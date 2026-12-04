// Rules: CLI-81
// In a real browser: on a wide window, a workspace page's list (My bots) must not lie over the dashboard's side menu.
import { expect, test } from "@playwright/test";

test("CLI-81 every side menu item is the top element where it is drawn, and takes the click", async ({ page, isMobile }) => {
  // Below 760px there is no side menu next to a page (the menu is its own page).
  test.skip(isMobile, "no side menu next to a page on a phone");
  for (const width of [1024, 1400, 1920]) {
    await page.setViewportSize({ width, height: 900 });
    await page.goto("/dashboard.html");
    for (const link of await page.locator("nav.side a").all()) {
      const box = (await link.boundingBox())!;
      const onTop = await link.evaluate((element, [x, y]) => element.contains(document.elementFromPoint(x!, y!)),
        [box.x + box.width / 2, box.y + box.height / 2]);
      expect(onTop, `${await link.textContent()} at ${width}px`).toBe(true);
    }
    await page.locator("nav.side a", { hasText: "My apps" }).click({ timeout: 2000 });
    await expect(page).toHaveURL(/#apps$/);
  }
});

for (const lang of ["en", "fa"]) {
  test(`CLI-81 CLI-141 bot rows and backup retention fit at 320px (${lang})`, async ({ page, context }) => {
    await page.setViewportSize({ width: 320, height: 740 });
    await page.addInitScript(language => localStorage.setItem("dalan.lang", language), lang);
    await context.addCookies(["full=1", "persona=admin"].map(cookie => {
      const [name, value] = cookie.split("=");
      return { name: name!, value: value!, url: "http://localhost:4173" };
    }));

    await page.goto("/dashboard/bots");
    const bot = page.locator(".bot-list a.line").first();
    await expect(bot).toBeVisible();
    await page.evaluate(() => document.fonts.ready);
    expect(await bot.evaluate(row => row.scrollWidth <= row.clientWidth)).toBe(true);

    await page.goto("/dashboard/admin/backup");
    const keep = page.locator("#backup-keep");
    await expect(keep).toBeVisible();
    await page.evaluate(() => document.fonts.ready);
    expect(await keep.evaluate(select => select.getBoundingClientRect().width <= select.parentElement!.clientWidth)).toBe(true);
  });
}
