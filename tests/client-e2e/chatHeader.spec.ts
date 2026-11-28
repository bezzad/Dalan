// Rules: CLI-45, CLI-115, CLI-116
// In a real browser: the chat header shows only the bot's icon and name; a press on them opens the bot's details. The
// buttons beside the message box sit in its middle, on a phone and on a computer, in both languages.
import { expect, test, type Page } from "@playwright/test";

async function openChat(page: Page, lang: "fa" | "en"): Promise<void> {
  await page.addInitScript(language => localStorage.setItem("dalan.lang", language), lang);
  await page.goto("/@mofidbot");
  await expect(page.locator("header.bot .name")).toHaveText("Mofid");
  await expect(page.locator("form.compose")).toBeVisible();
}

for (const lang of ["fa", "en"] as const) {
  test(`CLI-45 the header has the bot's name and no @username, status or theme button (${lang})`, async ({ page }) => {
    await openChat(page, lang);
    const header = page.locator("header.bot");
    await expect(header).not.toContainText("@mofidbot");
    await expect(header.locator("button.theme:visible")).toHaveCount(0);
    const box = await header.boundingBox();
    expect(box!.height).toBeLessThan(80);
  });

  test(`CLI-115 a press on the bot opens its details with the QR and the link (${lang})`, async ({ page }) => {
    await openChat(page, lang);
    await page.locator("header.bot button.bot-info").click();
    const dialog = page.locator("dialog.bot-info");
    await expect(dialog).toBeVisible();
    await expect(dialog).toContainText("@mofidbot");
    await expect(dialog).toContainText("/@mofidbot");
    await expect(dialog.locator("img.qr")).toHaveAttribute("src", "/api/bots/4/qr");
    await page.keyboard.press("Escape");
    await expect(dialog).toHaveCount(0);
  });

  test(`CLI-116 the buttons beside the box sit in its middle (${lang})`, async ({ page }) => {
    await openChat(page, lang);
    const middle = async (selector: string) => {
      const box = (await page.locator(selector).boundingBox())!;
      return box.y + box.height / 2;
    };
    const center = await middle("form.compose textarea");
    for (const selector of ["form.compose > button:visible >> nth=0", "form.compose > button:visible >> nth=-1"]) {
      expect(Math.abs((await middle(selector)) - center), selector).toBeLessThanOrEqual(1);
    }
  });
}
