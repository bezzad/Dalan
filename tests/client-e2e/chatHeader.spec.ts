// Rules: CLI-45, CLI-115, CLI-116, CLI-153, CLI-223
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

// CLI-153: a bot linked to the PC with the console shows the Console app's icon before the bell; another bot shows none.
for (const lang of ["fa", "en"] as const) {
  test(`CLI-153 the Console app's icon is in the header of a linked bot, and opens the console (${lang})`, async ({ page, context }) => {
    await page.addInitScript(language => localStorage.setItem("dalan.lang", language), lang);
    await page.goto("/@pcbot");
    await expect(page.locator("header.bot .name")).toHaveText("PC bot");
    const button = page.locator("header.bot button.console");
    await expect(button).toBeVisible();
    await expect(button).toHaveAttribute("aria-label", lang === "fa" ? "کنسول" : "Console");
    // The Console app's own icon: the orange frame and the green dot, not a plain glyph.
    await expect(button.locator("svg [fill='#d97757'], svg [stroke='#d97757']").first()).toBeAttached();
    await expect(button.locator("svg circle[fill='#3fb950']")).toBeAttached();
    const box = (await button.boundingBox())!;
    expect(box.width).toBeGreaterThanOrEqual(32);
    const header = (await page.locator("header.bot").boundingBox())!;
    expect(box.x).toBeGreaterThanOrEqual(header.x);
    expect(box.x + box.width).toBeLessThanOrEqual(header.x + header.width);
    const search = (await page.locator("header.bot button.search").boundingBox())!;
    expect(Math.abs(box.y + box.height / 2 - (search.y + search.height / 2))).toBeLessThanOrEqual(2);
    const popup = context.waitForEvent("page");
    await button.click();
    expect((await popup).url()).toContain(`/console/.dalan/passkey/open?lang=${lang}`);
  });

  test(`CLI-153 a bot with no console link has no console icon (${lang})`, async ({ page }) => {
    await page.addInitScript(language => localStorage.setItem("dalan.lang", language), lang);
    await page.goto("/@mofidbot");
    await expect(page.locator("header.bot .name")).toHaveText("Mofid");
    await expect(page.locator("header.bot button.console:visible")).toHaveCount(0);
  });
}

// CLI-153: the builder's own bot with no site link still gets the console of their PC (a passkey site); another user's does not.
for (const lang of ["fa", "en"] as const) {
  test(`CLI-153 an unlinked bot of the builder shows the console icon when a console is installed (${lang})`, async ({ page, context }) => {
    await context.addCookies([{ name: "console", value: "1", url: "http://localhost:4173" }]);
    await page.addInitScript(language => localStorage.setItem("dalan.lang", language), lang);
    await page.goto("/@mofidbot");
    await expect(page.locator("header.bot .name")).toHaveText("Mofid");
    await expect(page.locator("header.bot button.console:visible")).toBeVisible();
  });
}

for (const lang of ["fa", "en"] as const) {
  test(`CLI-223 Send is a named paper plane icon (${lang})`, async ({ page }, info) => {
    await page.setViewportSize({ width: 390, height: 740 });
    await openChat(page, lang);
    const send = page.locator("form.compose").getByRole("button", { name: lang === "fa" ? "ارسال" : "Send", exact: true });
    await expect(send).toBeVisible();
    await expect(send).toHaveText("");
    await expect(send.locator("svg.glyph")).toBeVisible();
    // The plane points to the end side: mirrored in Persian only.
    await expect(send.locator("svg.glyph")).toHaveCSS("transform", lang === "fa" ? "matrix(-1, 0, 0, 1, 0, 0)" : "none");
    const size = (await send.boundingBox())!;
    expect(Math.abs(size.width - size.height)).toBeLessThanOrEqual(1);
    await page.locator("form.compose textarea").fill(lang === "fa" ? "سلام" : "Hello");
    await info.attach(`send-${lang}`, { body: await page.screenshot(), contentType: "image/png" });
  });
}
