// Rules: CLI-112
// In a real browser, in both languages, on a computer and on an iPhone: the login screen is the gate and the name above
// one card; labels over their boxes with the same space; the password eye; "Forgot password?" and "Sign up" open the SMS
// login; the other ways are equal full-width buttons; language and theme sit in the top corner; nothing scrolls sideways.
import { expect, test, type Page } from "@playwright/test";

async function open(page: Page, lang: "fa" | "en", path = "/dashboard/bots"): Promise<void> {
  await page.context().addCookies([{ name: "guest", value: "1", url: "http://localhost:4173" }]);
  await page.addInitScript(value => {
    localStorage.setItem("dalan.lang", value);
    localStorage.setItem("dalan.theme", "light");
  }, lang);
  await page.goto(path);
  await expect(page.locator("main.login .card")).toBeVisible();
}

const words = {
  en: { forgot: "Forgot password?", signUp: "Sign up with your mobile number", show: "Show password", hide: "Hide password", sms: "Log in by SMS" },
  fa: { forgot: "رمز عبور را فراموش کرده‌اید؟", signUp: "با شماره‌ی موبایل ثبت‌نام کنید", show: "نمایش رمز عبور", hide: "پنهان کردن رمز عبور", sms: "ورود با پیامک" },
};

for (const lang of ["en", "fa"] as const) {
  const w = words[lang];

  test(`CLI-112 the login card: gate, name, fields, one primary button, the other ways and the footer (${lang})`, async ({ page }) => {
    await open(page, lang);
    const card = page.locator("main.login .card");
    const head = page.locator("main.login h1.login-head");
    await expect(head.locator(".gate")).toBeVisible();
    // The name sits above the card, in the middle.
    const headBox = (await head.boundingBox())!;
    const cardBox = (await card.boundingBox())!;
    expect(headBox.y + headBox.height).toBeLessThanOrEqual(cardBox.y);
    expect(Math.abs(headBox.x + headBox.width / 2 - (cardBox.x + cardBox.width / 2))).toBeLessThanOrEqual(2);
    // One primary button in the card.
    await expect(card.locator("button.primary")).toHaveCount(1);
    // A label above each box, always the same space between them.
    const gaps: number[] = [];
    for (const id of ["login", "password"]) {
      const label = (await card.locator(`label[for=${id}]`).boundingBox())!;
      const input = (await card.locator(`#${id}`).boundingBox())!;
      gaps.push(Math.round(input.y - (label.y + label.height)));
    }
    expect(Math.abs(gaps[0]! - gaps[1]!)).toBeLessThanOrEqual(3);
    // The other ways: full-width buttons of one height and the same space between them.
    const ways = card.locator(".button.way");
    await expect(ways).toHaveCount(3);
    const boxes = await Promise.all([0, 1, 2].map(async i => (await ways.nth(i).boundingBox())!));
    const submit = (await card.locator("button.primary").boundingBox())!;
    for (const box of boxes) {
      expect(Math.abs(box.width - submit.width)).toBeLessThanOrEqual(1);
      expect(Math.abs(box.height - boxes[0]!.height)).toBeLessThanOrEqual(1);
    }
    expect(Math.abs((boxes[1]!.y - boxes[0]!.y) - (boxes[2]!.y - boxes[1]!.y))).toBeLessThanOrEqual(1);
    // "or" between the form and the other ways, and the footer row last.
    await expect(card.locator(".or")).toBeVisible();
    await expect(card.locator(".card-foot")).toContainText(w.signUp);
    // No sideways scroll.
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBe(true);
  });

  test(`CLI-112 the eye shows and hides the password, at the page's end side (${lang})`, async ({ page }) => {
    await open(page, lang);
    const secret = page.locator("#password");
    const eye = page.locator(".secret button.eye");
    await secret.fill("my secret");
    await expect(eye).toHaveAttribute("aria-label", w.show);
    await eye.click();
    await expect(secret).toHaveAttribute("type", "text");
    await expect(eye).toHaveAttribute("aria-label", w.hide);
    await expect(eye).toHaveAttribute("aria-pressed", "true");
    await eye.click();
    await expect(secret).toHaveAttribute("type", "password");
    // The eye is inside the box, at the end side of the page: right in English, left in Persian.
    const box = (await secret.boundingBox())!;
    const icon = (await eye.boundingBox())!;
    expect(icon.y).toBeGreaterThanOrEqual(box.y - 1);
    expect(icon.y + icon.height).toBeLessThanOrEqual(box.y + box.height + 1);
    if (lang === "fa") expect(icon.x - box.x).toBeLessThanOrEqual(2);
    else expect(box.x + box.width - (icon.x + icon.width)).toBeLessThanOrEqual(2);
    // "Forgot password?" sits on the password label's line, at its end.
    const forgot = (await page.locator("button.forgot").boundingBox())!;
    const label = (await page.locator("label[for=password]").boundingBox())!;
    expect(Math.abs(forgot.y + forgot.height / 2 - (label.y + label.height / 2))).toBeLessThanOrEqual(3);
  });

  test(`CLI-112 "Forgot password?" and "Sign up" open the SMS login; Back returns with the footer (${lang})`, async ({ page }) => {
    await open(page, lang);
    for (const link of [page.locator("button.forgot"), page.locator(".card-foot button.small")]) {
      await link.click();
      await expect(page.locator("#phone")).toBeVisible();
      await expect(page.locator(".card-foot")).toBeHidden();
      await page.locator(".card form button.back").filter({ hasText: lang === "en" ? "Back" : "بازگشت" }).click();
      await expect(page.locator("#password")).toBeVisible();
      await expect(page.locator(".card-foot")).toBeVisible();
    }
    await page.locator(".button.way.sms").click();
    await expect(page.locator("#phone")).toBeVisible();
  });

  test(`CLI-112 the language and theme buttons sit in the top corner and work before the login (${lang})`, async ({ page }) => {
    await open(page, lang);
    const corner = page.locator(".login-corner");
    const box = (await corner.boundingBox())!;
    const width = page.viewportSize()!.width;
    expect(box.y).toBeLessThanOrEqual(24);
    // The end side: right in English, left in Persian.
    if (lang === "fa") expect(box.x).toBeLessThanOrEqual(24);
    else expect(width - (box.x + box.width)).toBeLessThanOrEqual(24);
    await corner.locator("button.theme").click();
    await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
    await corner.locator("button.lang").click();
    await expect(page.locator("html")).toHaveAttribute("lang", lang === "en" ? "fa" : "en");
    await expect(page.locator("main.login .card")).toBeVisible();
  });

  test(`CLI-112 the two-step code keeps its label, box and "Don't ask on this device" (${lang})`, async ({ page }) => {
    await open(page, lang, "/?totp=ticket");
    await expect(page.locator("label[for=totp]")).toBeVisible();
    await expect(page.locator("#totp")).toBeVisible();
    await expect(page.locator("#totp-trust")).toBeVisible();
    await expect(page.locator(".card-foot")).toBeHidden();
  });
}
