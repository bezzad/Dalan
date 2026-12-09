import { expect, test } from "@playwright/test";

for (const [language, name] of [["fa", "پشتیبانی"], ["en", "Support"]] as const) {
  test(`SUP-05 mirrors the launcher and panel with the language (${language})`, async ({ page }) => {
    await page.addInitScript(lang => localStorage.setItem("dalan.lang", lang), language);
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto("/guide/console");
    const launcher = page.getByRole("button", { name, exact: true });
    await expect(launcher).toBeVisible();
    const launcherEdge = await launcher.evaluate(element => {
      const { left, right } = element.getBoundingClientRect();
      return left < innerWidth - right ? "left" : "right";
    });
    const expectedEdge = language === "fa" ? "left" : "right";
    expect(launcherEdge).toBe(expectedEdge);

    await page.setViewportSize({ width: 1280, height: 844 });
    await launcher.click();
    const panelEdge = await page.locator(".support-panel").evaluate(element => {
      const { left, right } = element.getBoundingClientRect();
      return left < innerWidth - right ? "left" : "right";
    });
    expect(panelEdge).toBe(expectedEdge);
  });
}

test("SUP-05 opens a relevant answer in place and sends the same draft", async ({ page }) => {
  await page.goto("/guide/bot?bot=samplebot");
  const launcher = page.getByRole("button", { name: "پشتیبانی", exact: true });
  await expect(launcher).toHaveText("");
  await launcher.click();
  const panel = page.getByRole("dialog");
  const input = panel.getByRole("textbox", { name: "متن پیام" });
  await input.fill("zxqvpt");
  await expect(panel.locator("details")).toHaveCount(0);
  await expect(panel.getByRole("button", { name: "ارسال پیام", exact: true })).toBeVisible();
  await input.fill("چطور بات بسازم؟");
  await panel.getByText("راهنمای راه‌اندازی بات", { exact: true }).click();
  await expect(panel.getByText(/یک پیام آزمایشی بفرستید/)).toBeVisible();
  await expect(page).toHaveURL(/\/guide\/bot\?bot=samplebot$/);
  await expect(input).toHaveValue("چطور بات بسازم؟");
  await page.route("**/api/contact", async route => {
    expect(route.request().postDataJSON()).toMatchObject({ text: expect.stringMatching(/چطور بات بسازم؟[\s\S]*samplebot/) });
    await route.fulfill({ status: 201, json: { id: 8, pending: false } });
  });
  await page.route("**/api/support/8", route => route.fulfill({ json: {
    id: 8, subject: "Bot setup", read: true, resolved: false, before: null, sender: null, messages: [],
  } }));
  await panel.getByRole("button", { name: "ارسال پیام", exact: true }).click();
  await expect(panel.getByText("Bot setup", { exact: true })).toBeVisible();
});

test.describe("SUP-05 mobile overlay", () => {
  test.use({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, isMobile: true, hasTouch: true });
  test("blocks taps, wheel and keyboard focus on the underlying page", async ({ page }) => {
    await page.goto("/guide/console");
    const launcher = page.getByRole("button", { name: "پشتیبانی", exact: true });
    await expect(launcher).toBeVisible();
    await page.evaluate(() => {
      window.scrollTo(0, 470);
      const button = document.createElement("button");
      button.id = "support-underneath";
      button.textContent = "Make token";
      button.style.cssText = "position:fixed;top:80px;left:40px;z-index:20";
      button.onclick = () => { document.body.dataset.testUnderlying = "clicked"; };
      document.body.append(button);
    });
    const initialScroll = await page.evaluate(() => window.scrollY);
    expect(initialScroll).toBeGreaterThan(0);
    expect(await page.evaluate(() => document.elementFromPoint(62, 95)?.id)).toBe("support-underneath");
    await launcher.tap();
    const panel = page.getByRole("dialog");
    await page.touchscreen.tap(62, 95);
    const client = await page.context().newCDPSession(page);
    await client.send("Input.dispatchTouchEvent", { type: "touchStart", touchPoints: [{ x: 100, y: 200 }] });
    await client.send("Input.dispatchTouchEvent", { type: "touchMove", touchPoints: [{ x: 100, y: 65 }] });
    await client.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
    await page.mouse.move(62, 95);
    await page.mouse.wheel(0, 620);
    await expect.poll(() => page.evaluate(() => document.body.dataset.testUnderlying)).toBeUndefined();
    await panel.getByRole("textbox", { name: "متن پیام" }).tap();
    await expect(panel.getByRole("textbox", { name: "متن پیام" })).toBeFocused();
    await page.keyboard.press("Tab");
    await expect.poll(() => panel.evaluate(element => element.contains(document.activeElement))).toBe(true);
    await panel.getByRole("button", { name: "بستن", exact: true }).tap();
    await expect(panel).not.toBeVisible();
    await expect(launcher).toBeFocused();
    await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(initialScroll);
  });
});

test("CLI-57 guest contact submits a challenge and displays email confirmation", async ({ page }) => {
  await page.context().addCookies([{ name: "guest", value: "1", url: "http://localhost:4173" }]);
  await page.route("**/api/support/challenge", route => route.fulfill({ json: {
    id: "challenge", image_url: "/challenge.bmp", audio_url: "/challenge.wav",
  } }));
  await page.route("**/api/contact", async route => {
    expect(route.request().postDataJSON()).toMatchObject({ email: "guest@example.com", subject: "Install",
      text: "Cannot install", challenge_id: "challenge", challenge_answer: "123456" });
    await route.fulfill({ status: 201, json: { id: 8, pending: true } });
  });
  await page.goto("/contact");
  await page.getByRole("textbox", { name: "ایمیل", exact: true }).fill("guest@example.com");
  await page.getByRole("textbox", { name: "موضوع" }).fill("Install");
  await page.getByRole("textbox", { name: "متن پیام" }).fill("Cannot install");
  await page.getByRole("textbox", { name: "رقم‌های چالش" }).fill("123456");
  await page.getByRole("button", { name: "ارسال", exact: true }).click();
  await expect(page.getByText("برای ادامه، پیوند تأیید را در ایمیلتان باز کنید.")).toBeVisible();
});
test("CLI-177 admins open a conversation and reply inside Dalan", async ({ page }) => {
  await page.context().addCookies([{ name: "persona", value: "admin", url: "http://localhost:4173" }]);
  await page.addInitScript(() => { localStorage.setItem("dalan.lang", "en"); localStorage.setItem("dalan.theme", "light"); });
  await page.route(/\/api\/admin\/support\/8(?:\?|$)/, async route => {
    const url = new URL(route.request().url());
    const cursor = url.searchParams.get("before");
    const message = (id: number | null, text: string, from_support: boolean) => ({ id, text, at: "2026-12-03T16:15:00Z", from_support });
    await route.fulfill({ json: {
      id: 8, subject: "Install mysite", read: true, resolved: false,
      sender: { user_id: 11, email: "guest@example.com", guest_verified_at: null },
      before: cursor ? null : 15,
      messages: cursor
        ? [message(null, "The site does not open after setup.", false), message(14, "I also tried a different browser.", false)]
        : [message(15, "We updated the settings. Please try again.", true)],
    } });
  });
  await page.route("**/api/admin/support/8/replies", async route => {
    expect(route.request().postDataJSON()).toMatchObject({ text: "Try again now" });
    await route.fulfill({ json: { id: 16, text: "Try again now", at: "2026-12-03T16:20:00Z", from_support: true } });
  });
  await page.goto("/dashboard/admin/messages");
  await expect(page.getByText("The site does not open after setup.")).toBeVisible();
  await expect(page.getByRole("button", { name: "Older rows" })).toHaveCount(0);
  await page.getByRole("link", { name: "Open", exact: true }).click();
  await expect(page).toHaveURL(/\/dashboard\/admin\/messages\/8$/);
  await expect(page.getByRole("link", { name: "User #11" })).toHaveAttribute("href", "/dashboard/admin/users/11");
  await expect(page.locator(".support-thread .messages p")).toHaveText([
    "The site does not open after setup.", "I also tried a different browser.", "We updated the settings. Please try again.",
  ]);
  await expect(page.getByRole("button", { name: "Earlier messages" })).toHaveCount(0);
  await page.getByRole("textbox", { name: "Message", exact: true }).fill("Try again now");
  await page.getByRole("button", { name: "Send", exact: true }).click();
  await expect(page.getByText("Try again now")).toBeVisible();
});

test("SUP-01 scrolling loads more support topics without a paging button", async ({ page }) => {
  await page.addInitScript(() => { localStorage.setItem("dalan.lang", "en"); });
  await page.route(/\/api\/support(?:\?|$)/, async route => {
    const cursor = new URL(route.request().url()).searchParams.get("before");
    const ids = cursor === null ? Array.from({ length: 12 }, (_, index) => 13 - index) : cursor === "2" ? [1] : [];
    await route.fulfill({ json: { rows: ids.map(id => ({
      id, subject: `Topic ${id}`, preview: `Message ${id}`, unread: false, resolved: false,
      updated_at: "2026-12-03T16:15:00Z", user_id: null, email: null,
    })) } });
  });
  await page.goto("/support");
  await expect(page.getByText("Topic 13", { exact: true })).toBeVisible();
  await expect(page.getByText("Topic 1", { exact: true })).toHaveCount(0);
  await page.getByText("Topic 2", { exact: true }).scrollIntoViewIfNeeded();
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  await expect(page.getByText("Topic 1", { exact: true })).toBeVisible();
  await expect(page.getByRole("button", { name: "Older rows" })).toHaveCount(0);
});
