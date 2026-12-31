// Rules: CLI-162, CLI-164, CLI-180, CLI-182, CLI-198
// In a real browser: the console guide for a visitor and for a builder: it fits every screen, a picture stands beside its text on a
// computer and under it on a phone, only the pictures of this language and theme are asked for, and a press never loses the place.
import { expect, test, type Page } from "@playwright/test";

type Lang = "en" | "fa";

async function open(page: Page, lang: Lang, cookies: Record<string, string>, theme: "light" | "dark" = "light"): Promise<void> {
  await page.addInitScript(([l, t]) => {
    localStorage.setItem("dalan.lang", l!);
    localStorage.setItem("dalan.theme", t!);
    localStorage.setItem("dalan.consent", "required");
  }, [lang, theme]);
  await page.context().addCookies(Object.entries(cookies).map(([name, value]) => ({ name, value, url: "http://localhost:4173" })));
  await page.goto("/guide/console");
  await expect(page.locator("ol.flow > li.flow-step")).toHaveCount(12);
}

/** Scrolls through the whole page, so every lazy picture that will be shown is asked for. */
async function walk(page: Page): Promise<void> {
  for (let y = 0; y <= await page.evaluate(() => document.documentElement.scrollHeight); y += 400) {
    await page.evaluate(top => window.scrollTo({ top, behavior: "instant" }), y);
    await page.waitForTimeout(30);
  }
}

const steps = (page: Page) => page.locator("ol.flow > li.flow-step");

for (const lang of ["en", "fa"] as const) {
  for (const [width, height] of [[320, 740], [390, 844], [740, 360], [1280, 800]] as const) {
    test(`CLI-162 a visitor reads the whole guide with no sideways scroll at ${width}x${height} (${lang})`, async ({ page }) => {
      await page.setViewportSize({ width, height });
      await open(page, lang, { guest: "1" });
      // The help opened too: a long message or command stays inside.
      await page.locator("details.help-item").evaluateAll(items => items.forEach(item => { (item as HTMLDetailsElement).open = true; }));
      await walk(page);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width);
      expect(await page.locator(".content h2, .content h3, .content h4, .content p, .content li, .content .device, .content .command-line, .content .pill-line, .content button").evaluateAll(items => items.filter(item => {
        const box = item.getBoundingClientRect();
        return box.width > 0 && (box.left < -1 || box.right > innerWidth + 1);
      }).map(item => item.className || item.textContent))).toEqual([]);
    });
  }

  test(`CLI-162 a picture stands beside its text on a computer and under it on a phone (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 800 });
    await open(page, lang, { guest: "1" });
    const part = steps(page).nth(5).locator(".flow-beside");
    const boxes = () => Promise.all([part.locator(".flow-text").boundingBox(), part.locator(".device").boundingBox()]);
    let [text, phone] = await boxes();
    if (lang === "en") expect(text!.x + text!.width).toBeLessThanOrEqual(phone!.x);
    else expect(phone!.x + phone!.width).toBeLessThanOrEqual(text!.x);
    expect(Math.abs(text!.y - phone!.y)).toBeLessThanOrEqual(1);
    await page.setViewportSize({ width: 390, height: 844 });
    [text, phone] = await boxes();
    expect(phone!.y).toBeGreaterThanOrEqual(text!.y + text!.height);
  });

  test(`CLI-198 the guide asks only for its own pictures of this language and theme, and nothing moves when they come (${lang})`, async ({ page }) => {
    const asked: string[] = [];
    page.on("request", request => asked.push(request.url()));
    await page.setViewportSize({ width: 1280, height: 800 });
    await open(page, lang, { guest: "1" }, "dark");
    // Measure lazy pictures against the final text layout, after the web fonts replace fallback fonts.
    await page.evaluate(() => document.fonts.ready);
    const height = await page.evaluate(() => document.documentElement.scrollHeight);
    await walk(page);
    expect(await page.evaluate(() => document.documentElement.scrollHeight)).toBe(height);
    const pictures = [...new Set(asked.filter(url => url.includes("/console-shots/")))];
    expect(pictures.length).toBe(9);
    for (const url of pictures) expect(url).toContain(`-${lang}-dark.webp`);
    expect(asked.filter(url => /^https?:/.test(url) && new URL(url).host !== new URL(page.url()).host)).toEqual([]);
  });

  test(`CLI-180 a pick of the system changes the later steps, keeps the place and the pictures (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 800 });
    await open(page, lang, { guest: "1" });
    await walk(page);
    let again = 0;
    page.on("request", request => { if (request.url().includes("/console-shots/")) again++; });
    const pick = steps(page).nth(2).locator('[data-key="os-windows"]');
    await pick.scrollIntoViewIfNeeded();
    const before = (await pick.boundingBox())!.y;
    await pick.click();
    await expect(steps(page).nth(2).locator(".pill-line")).toContainText("install.ps1");
    await expect(steps(page).nth(4)).toContainText("Administrator");
    expect(Math.abs((await pick.boundingBox())!.y - before)).toBeLessThanOrEqual(1);
    expect(again).toBe(0);
  });

  test(`CLI-180 the guide page: the three cards share both edges, the last line sits on the centre of its button (${lang})`, async ({ page }) => {
    await page.addInitScript(l => localStorage.setItem("dalan.lang", l), lang);
    await page.context().addCookies([{ name: "guest", value: "1", url: "http://localhost:4173" }]);
    await page.setViewportSize({ width: 1280, height: 800 });
    await page.goto("/guide");
    await expect(page.locator(".choices.three article")).toHaveCount(3);
    const cards = await page.locator(".choices.three article").evaluateAll(all => all.map(card => { const { top, bottom, width } = card.getBoundingClientRect(); return { top, bottom, width }; }));
    for (const card of cards.slice(1)) for (const side of ["top", "bottom", "width"] as const) expect(Math.abs(card[side] - cards[0]![side])).toBeLessThanOrEqual(1);
    const [words, button] = await page.locator(".guide-login > *").evaluateAll(all => all.map(part => { const { top, bottom } = part.getBoundingClientRect(); return (top + bottom) / 2; }));
    expect(Math.abs(words! - button!)).toBeLessThanOrEqual(1);
  });

  test(`CLI-162 the first step of a visitor opens the login (${lang})`, async ({ page }) => {
    await open(page, lang, { guest: "1" });
    await expect(page.locator("ol.flow .waiting")).toHaveCount(0);
    await steps(page).nth(0).getByRole("button", { name: lang === "fa" ? "ورود" : "Log in", exact: true }).click();
    await expect(page.locator("main.login, .login .card").first()).toBeVisible();
  });

  test(`CLI-162 a builder makes a key in the guide, hidden until the eye, and copies the setup command (${lang})`, async ({ page }) => {
    await page.route("**/api/account/keys", route => route.request().method() === "POST"
      ? route.fulfill({ json: { id: 9, name: "console", key: "dalan_demo000000000000" } }) : route.fallback());
    await open(page, lang, { full: "1" });
    await steps(page).nth(3).getByRole("button", { name: lang === "fa" ? "ساخت کلید" : "Make key", exact: true }).click();
    const code = steps(page).nth(3).locator(".command-line code");
    await expect(code).toContainText("dalan login ");
    await expect(code).not.toContainText("dalan_demo");
    await steps(page).nth(3).locator(".eye").click();
    await expect(code).toContainText("dalan_demo000000000000");
    await expect(steps(page).nth(4).locator(".command-line code")).toHaveText("dalan console setup --name shell");
    await expect(steps(page).nth(6).locator(".waiting")).toBeVisible();
  });

  test(`CLI-162 the help opens with the keyboard (${lang})`, async ({ page }) => {
    await open(page, lang, { guest: "1" });
    const first = page.locator("details.help-item").first();
    await first.locator("summary").focus();
    await page.keyboard.press("Enter");
    await expect(first).toHaveAttribute("open", "");
    await expect(first.locator("p").first()).toBeVisible();
    // A message of a program looks like code, never like the green quote of a chat reply.
    await expect(page.locator(".help-message").first()).toHaveCSS("border-left-width", "1px");
    await expect(page.locator(".help-message").first()).toHaveCSS("border-right-width", "1px");
  });

  // The bot and site guides wait the same way (withNumbers), so this one stands for all.
  test(`CLI-162 nothing on the screen jumps while a guide waits for the settings (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.addInitScript(() => {
      const seen = window as unknown as { moved: number };
      seen.moved = 0;
      new PerformanceObserver(list => {
        for (const entry of list.getEntries()) seen.moved += (entry as unknown as { value: number }).value;
      }).observe({ type: "layout-shift", buffered: true });
    });
    await page.route("**/api/public/settings", async route => {
      await new Promise(done => setTimeout(done, 800));
      await route.continue();
    });
    await open(page, lang, { guest: "1" });
    await expect(page.locator(".page .content")).not.toHaveAttribute("aria-busy");
    // Two frames, so the browser has reported the last move.
    await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))));
    expect(await page.evaluate(() => (window as unknown as { moved: number }).moved)).toBeLessThan(0.1);
  });
}
