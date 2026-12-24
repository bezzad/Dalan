// SITE-61, SITE-62: the device page (its real script, device.js) under the production CSP. The owner pressed every part of it
// (2026-12-09) and nothing happened: a syntax error stopped the whole script, so the QR stayed an empty white bar.
import { test, expect, type Page } from "@playwright/test";

/** Opens the page; any script error fails the test. */
async function open(page: Page, lang: "en" | "fa") {
  const errors: string[] = [];
  page.on("pageerror", error => errors.push(error.message));
  // The browser's own line for an answer of 400 (a wrong code) is not a script error.
  page.on("console", message => { if (message.type() === "error" && !message.text().startsWith("Failed to load resource")) errors.push(message.text()); });
  await page.context().addCookies([{ name: "lang", value: lang, url: "http://localhost:4173" }]);
  await page.goto("/.dalan/passkey/device?r=%2F");
  return errors;
}

for (const lang of ["en", "fa"] as const) {
  test(`SITE-61 the QR is drawn in the page and New code makes a new one (${lang})`, async ({ page }) => {
    const errors = await open(page, lang);
    const svg = page.locator("#qr svg");
    await expect(svg).toBeVisible();
    expect((await svg.boundingBox())!.height).toBeGreaterThan(100);
    await expect(page.locator("#left")).toHaveText(lang === "en" ? /^[0-9]+:[0-9]{2}$/ : /^[۰-۹]+:[۰-۹]{2}$/);
    const first = await svg.getAttribute("data-code");
    const asked = page.waitForRequest(request => request.method() === "POST" && request.url().endsWith("/.dalan/passkey/device"));
    await page.locator("#new").click();
    await asked;
    await expect(svg).not.toHaveAttribute("data-code", first!);
    await expect(page.locator("#toast")).toContainText(lang === "en" ? "A new code is ready." : "کد جدید ساخته شد.");
    // Rule 7: nothing from another host.
    const foreign = await page.evaluate(() => performance.getEntriesByType("resource").map(entry => entry.name).filter(name => !name.startsWith(location.origin)));
    expect(foreign).toEqual([]);
    expect(errors).toEqual([]);
  });

  test(`SITE-61 Copy link copies the link of the QR (${lang})`, async ({ page, context }) => {
    await context.grantPermissions(["clipboard-read", "clipboard-write"]);
    const errors = await open(page, lang);
    await expect(page.locator("#qr svg")).toBeVisible();
    await page.locator("#copy").click();
    await expect(page.locator("#toast")).toContainText(lang === "en" ? "The link is copied." : "پیوند کپی شد.");
    expect(await page.evaluate(() => navigator.clipboard.readText())).toMatch(new RegExp(`/\\.dalan/passkey/register\\?lang=${lang}#token[0-9]+$`));
    expect(errors).toEqual([]);
  });

  test(`SITE-62 Approve sends the typed code and says so in a toast (${lang})`, async ({ page }) => {
    const errors = await open(page, lang);
    await expect(page.locator("#qr svg")).toBeVisible();
    const toast = page.locator("#toast");
    await page.locator("#approve").click();
    await expect(toast).toContainText(lang === "en" ? "Type the six-digit code." : "کد شش‌رقمی را وارد کنید.");
    await page.locator("#code").fill("000000");
    await page.locator("#approve").click();
    await expect(toast).toContainText(lang === "en" ? "This code was not found" : "این کد پیدا نشد");
    await expect(toast).toHaveAttribute("data-kind", "error");
    await page.locator("#code").fill("123456");
    const sent = page.waitForRequest(request => request.url().endsWith("/.dalan/passkey/approve"));
    await page.locator("#approve").click();
    expect((await sent).postDataJSON()).toEqual({ code: "123456" });
    await expect(toast).toContainText(lang === "en" ? "The computer of «console» is approved." : "کامپیوتر «console» تأیید شد.");
    await expect(toast).toHaveAttribute("data-kind", "ok");
    await expect(page.locator("#code")).toHaveValue("");
    expect(errors).toEqual([]);
  });
}
