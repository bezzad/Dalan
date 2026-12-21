// Rules: CLI-195, CLI-196
// My consoles in a real browser, both languages, both themes, at 320px, 360x740, 740x360 and a computer: the lock command is
// on its own line under its sentence, as wide as its box, and readable; the state is a badge; the help is said once; the card
// has no empty gap on top.
import { expect, test, type Page } from "@playwright/test";

const sites = { domain: "localhost", scheme: "http", tunnel_url: "", sites: [
  { id: 3, name: "terminal", url: "http://terminal.localhost", online: true, login_mode: "passkey", locked: false },
  { id: 4, name: "laptop", url: "http://laptop.localhost", online: false, login_mode: "passkey", locked: true },
  { id: 5, name: "desk", url: "http://desk.localhost", online: true, login_mode: "passkey", locked: false }] };

async function open(page: Page, lang: "en" | "fa", theme: "light" | "dark", width: number, height: number): Promise<void> {
  await page.setViewportSize({ width, height });
  await page.addInitScript(([l, m]) => {
    localStorage.setItem("dalan.lang", l);
    localStorage.setItem("dalan.theme", m);
    localStorage.setItem("dalan.consent", "required");
  }, [lang, theme]);
  await page.context().addCookies([{ name: "full", value: "1", url: "http://localhost:4173" }]);
  await page.route("**/api/sites", route => route.fulfill({ json: sites }));
  await page.goto("/dashboard/consoles");
  await expect(page.locator(".note-box .command-line").first()).toBeVisible();
}

const sizes = [[320, 640], [360, 740], [740, 360], [1280, 800]] as const;
for (const lang of ["en", "fa"] as const) for (const theme of ["light", "dark"] as const) for (const [width, height] of sizes) {
  test(`CLI-195 the lock command is on its own line, as wide as its box (${lang}, ${theme}, ${width}x${height})`, async ({ page }) => {
    await open(page, lang, theme, width, height);
    const boxes = page.locator(".note-box");
    await expect(boxes).toHaveCount(2);
    for (let i = 0; i < 2; i++) {
      const box = boxes.nth(i), sentence = box.locator("> p"), line = box.locator(".command-line"), dark = line.locator(".line");
      const b = (await box.boundingBox())!, s = (await sentence.boundingBox())!, c = (await line.boundingBox())!, d = (await dark.boundingBox())!;
      // On its own line: under the sentence, never beside it.
      expect(c.y, "command under the sentence").toBeGreaterThanOrEqual(s.y + s.height - 1);
      // As wide as the box inside its padding: it fails when the command is narrower than its box.
      const pad = await box.evaluate(e => parseFloat(getComputedStyle(e).paddingLeft) + parseFloat(getComputedStyle(e).paddingRight) + 2);
      expect(c.width, "command as wide as the box").toBeGreaterThanOrEqual(b.width - pad - 1);
      // Readable: the dark box and the code are wide enough to show text, and the line scrolls inside it.
      expect(d.width, "dark box wide enough").toBeGreaterThanOrEqual(width <= 360 ? 120 : 240);
      const pre = await dark.locator("pre").evaluate(e => ({ client: e.clientWidth, overflowX: getComputedStyle(e).overflowX }));
      expect(pre.client).toBeGreaterThanOrEqual(100);
      expect(pre.overflowX).toBe("auto");
      // The command and Copy stay inside the box.
      expect(c.x).toBeGreaterThanOrEqual(b.x);
      expect(c.x + c.width).toBeLessThanOrEqual(b.x + b.width + 1);
    }
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBe(true);
  });
}

for (const lang of ["en", "fa"] as const) {
  test(`CLI-196 the state is a badge, the help is said once, and the card has no empty top (${lang})`, async ({ page }) => {
    await open(page, lang, "dark", 360, 740);
    const rows = page.locator(".console-list > li");
    await expect(rows).toHaveCount(3);
    await expect(page.locator(".site-state")).toHaveCount(0);
    await expect(page.locator(".console-row .line > .badge.ok")).toHaveCount(2);
    await expect(page.locator(".console-row .line > .badge.off")).toHaveCount(1);
    // The "Add a device" help: one line in the whole page, before the rows.
    const help = page.locator(".console-card-list > .note");
    await expect(help).toHaveCount(1);
    await expect(page.getByText(lang === "en" ? "Tap \"Add a device\"" : "«افزودن دستگاه»")).toHaveCount(1);
    // No empty gap: the first thing in the card is at its padding, and the first row follows the help without a gap over 24px.
    const card = (await page.locator(".console-card-list").boundingBox())!, h = (await help.boundingBox())!, r = (await rows.first().boundingBox())!;
    expect(h.y - card.y).toBeLessThanOrEqual(24);
    expect(r.y - (h.y + h.height)).toBeLessThanOrEqual(24);
  });
}
