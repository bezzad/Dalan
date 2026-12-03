// Rules: CON-30, CON-31
// The console's page in a real browser (Chromium, and WebKit as an iPhone): every code block of the chat has a copy button at its
// top right that copies only its text, in both languages and both themes; the chat bar shows the project as a badge.
import { expect, test, type Page } from "@playwright/test";

async function openNewSession(page: Page, language: "en" | "fa", theme: "light" | "dark") {
  await page.addInitScript(([lang, th]) => {
    localStorage.setItem("dalan.lang", lang); localStorage.setItem("dalan.theme", th);
    Object.defineProperty(navigator, "clipboard", { value: { writeText: async (text: string) => { (window as any).copied = text; } }, configurable: true });
  }, [language, theme]);
  await page.goto("/console/");
  await expect(page.locator("#home")).toBeVisible();
  await page.locator("#home-project .chip, #home-field .chip").first().click();
  await page.locator("#input").fill("hello");
  await page.locator("#composer").evaluate(form => (form as HTMLFormElement).requestSubmit());
  await expect(page.locator("#chat-title")).toContainText("ArcaneBot");
}

for (const [language, theme] of [["en", "light"], ["fa", "dark"]] as const) {
  test(`CON-31 the title of a new session carries the project (${language}, ${theme})`, async ({ page }) => {
    await openNewSession(page, language, theme);
    const badge = page.locator("#chat-title .badge");
    await expect(badge).toHaveText("ArcaneBot");
    await expect(page.locator("#chat-title")).toContainText(language === "en" ? "New session" : "سشن جدید");
    // it fits the bar: nothing scrolls sideways
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  });

  test(`CON-30 a code block has a copy button at its top right (${language}, ${theme})`, async ({ page }) => {
    await openNewSession(page, language, theme);
    await page.evaluate(() => {
      (window as any).add((window as any).md("Run:\n\n```bash\nnpm test\necho done\n```\n\nand `inline` stays plain."), "msg assistant");
      (window as any).addTool({ id: "t1", name: "Bash", summary: "ls", input: { command: "ls -la" } });
    });
    const boxes = page.locator("#messages .codebox");
    await expect(boxes).toHaveCount(2);
    // inline code has none
    await expect(page.locator("#messages code:not(pre code)").first()).toHaveText("inline");
    const answer = boxes.first();
    const pre = await answer.locator("pre").boundingBox(), button = await answer.locator(".copy-btn").boundingBox();
    expect(button!.y).toBeLessThan(pre!.y + 16);
    expect(button!.x + button!.width).toBeGreaterThan(pre!.x + pre!.width - 16);
    expect(button!.x + button!.width).toBeLessThanOrEqual(pre!.x + pre!.width);
    await answer.locator(".copy-btn").click();
    expect(await page.evaluate(() => (window as any).copied)).toBe("npm test\necho done");
    // a tool's box (closed until opened) copies its own text
    await page.locator("#messages .tool > summary").click();
    await page.locator("#messages .tool .copy-btn").click();
    expect(await page.evaluate(() => (window as any).copied)).toContain("ls -la");
  });
}

// CON-32: the terminal's paste key types the clipboard at once; a box to paste into opens only when the browser refuses.
test("CON-32 the paste key of the terminal pastes the clipboard at once", async ({ page }) => {
  await page.addInitScript(() => {
    (window as any).sent = [];
    Object.defineProperty(navigator, "clipboard", { value: { readText: async () => "npm test" }, configurable: true });
  });
  await page.goto("/console/");
  await expect(page.locator("#home")).toBeVisible();
  await page.evaluate(`show("term"); S.tws = { readyState: 1, send: (m) => window.sent.push(JSON.parse(m)) };`);
  await page.locator('.keys button[data-k="paste"]').dispatchEvent("click");  // the key row shows on a touch screen only
  await expect.poll(() => page.evaluate(() => (window as any).sent.filter((m: any) => m.t === "in"))).toEqual([{ t: "in", d: "npm test" }]);  // a phone also sends its size
  await expect(page.locator("dialog.modal")).toHaveCount(0);
});

test("CON-32 a refused clipboard opens the box to paste into", async ({ page }) => {
  await page.addInitScript(() => {
    Object.defineProperty(navigator, "clipboard", { value: { readText: async () => { throw new Error("denied"); } }, configurable: true });
  });
  await page.goto("/console/");
  await expect(page.locator("#home")).toBeVisible();
  await page.evaluate(`show("term"); S.tws = { readyState: 1, send: () => {} };`);
  await page.locator('.keys button[data-k="paste"]').dispatchEvent("click");  // the key row shows on a touch screen only
  await expect(page.locator("dialog.modal textarea")).toBeVisible();
});
