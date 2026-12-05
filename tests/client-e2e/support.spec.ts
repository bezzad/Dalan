import { expect, test } from "@playwright/test";

test("SUP-05 suggests a guide and carries the question into the form on Persian mobile", async ({ page }) => {
  await page.context().addCookies([{ name: "guest", value: "1", url: "http://localhost:4173" }]);
  await page.setViewportSize({ width: 390, height: 740 });
  await page.goto("/guide/bot?bot=samplebot");
  await page.getByRole("button", { name: "پشتیبانی", exact: true }).click();
  const panel = page.getByRole("dialog");
  await panel.getByRole("searchbox").fill("چطور بات بسازم؟");
  await expect(panel.getByRole("link", { name: "راهنمای راه‌اندازی بات" })).toBeVisible();
  await panel.getByRole("button", { name: "حل نشد، پیام به پشتیبانی" }).click();
  await expect(panel.getByRole("textbox", { name: "متن پیام" })).toHaveValue(/چطور بات بسازم؟/);
  await expect(panel.getByRole("textbox", { name: "متن پیام" })).toHaveValue(/samplebot/);
  await page.keyboard.press("Escape");
  await expect(panel).not.toBeVisible();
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
  await page.route("**/api/admin/support/8/replies", async route => {
    expect(route.request().postDataJSON()).toMatchObject({ text: "Try again now" });
    await route.fulfill({ json: { id: 16, text: "Try again now", at: "2026-12-03T16:20:00Z", from_support: true } });
  });
  await page.goto("/dashboard/admin/messages");
  await expect(page.getByText("The site does not open after setup.")).toBeVisible();
  await page.getByRole("link", { name: "Open", exact: true }).click();
  await expect(page).toHaveURL(/\/dashboard\/admin\/messages\/8$/);
  await expect(page.getByRole("link", { name: "User #11" })).toHaveAttribute("href", "/dashboard/admin/users/11");
  await expect(page.getByText("We updated the settings. Please try again.")).toBeVisible();
  await page.getByRole("textbox", { name: "Message", exact: true }).fill("Try again now");
  await page.getByRole("button", { name: "Send", exact: true }).click();
  await expect(page.getByText("Try again now")).toBeVisible();
});
