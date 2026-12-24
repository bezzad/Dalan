// Rules: CLI-26, CLI-201, CLI-202, CLI-205
// In a real browser: the console as the third product on the home page, and the preview of the showcase: it works with
// touch and keyboard, asks no server, stays still with reduced motion and fits a 320px phone.
import { expect, test, type Page } from "@playwright/test";

async function open(page: Page, path: "/" | "/showcase", lang: "en" | "fa", theme: "light" | "dark" = "light"): Promise<void> {
  await page.addInitScript(([l, t]) => {
    localStorage.setItem("dalan.lang", l!);
    localStorage.setItem("dalan.theme", t!);
    localStorage.setItem("dalan.consent", "required");
  }, [lang, theme]);
  await page.context().addCookies([{ name: "guest", value: "1", url: "http://localhost:4173" }]);
  await page.goto(path);
  await expect(page.locator(path === "/" ? ".hero h2" : ".from-dalan h2")).toBeVisible();
}

const words = {
  en: { send: "Send the request", next: "Next step", working: "Working", done: "Done", blocked: "Blocked", personal: /Personal/ },
  fa: { send: "ارسال درخواست", next: "گام بعد", working: "در حال کار", done: "تمام شد", blocked: "منتظر پیش‌نیاز", personal: /شخصی/ },
} as const;

/** Nothing in the part is cut at an edge, and the page does not scroll sideways. */
async function fits(page: Page, part: string): Promise<void> {
  const width = page.viewportSize()!.width;
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width);
  expect(await page.locator(`${part} :is(h2, h3, h4, p, li, button, a.button, figure)`).evaluateAll((items, max) => items.filter(item => {
    const box = item.getBoundingClientRect();
    return box.width > 1 && (box.left < -1 || box.right > max + 1);
  }).map(item => item.className || item.textContent), width)).toEqual([]);
}

for (const lang of ["en", "fa"] as const) {
  const w = words[lang];

  for (const [width, columns] of [[320, 1], [390, 1], [1280, 2]] as const) {
    test(`CLI-26 CLI-201 the two product cards at ${width}px stand in ${columns} column(s), then the console part, with nothing cut (${lang})`, async ({ page }) => {
      await page.setViewportSize({ width, height: 800 });
      await open(page, "/", lang);
      const cards = page.locator("#plans .product");
      await expect(cards).toHaveCount(2);
      const boxes = await cards.evaluateAll(items => items.map(item => item.getBoundingClientRect().toJSON()));
      expect(new Set(boxes.map(box => Math.round(box.top))).size).toBe(columns === 2 ? 1 : 2);
      expect(new Set(boxes.map(box => Math.round(box.width))).size).toBe(1);
      if (columns === 2) {
        // The titles, the pictures and the buttons share their lines.
        for (const part of ["h3", ".traffic", "a.button"]) {
          const tops = await cards.locator(part).evaluateAll(items => items.map(item => Math.round(item.getBoundingClientRect().top)));
          expect(new Set(tops).size, part).toBe(1);
        }
      }
      for (const box of await page.locator("#plans .box").all()) {
        expect(await box.evaluate(element => element.scrollWidth <= element.clientWidth + 1)).toBe(true);
      }
      // The two boxes of a picture never touch.
      for (const split of await cards.locator(".split").all()) {
        const [a, b] = await split.locator(".box").evaluateAll(items => items.map(item => item.getBoundingClientRect().toJSON()));
        if (b) expect(Math.max(a.left, b.left) - Math.min(a.right, b.right)).toBeGreaterThanOrEqual(4);
      }
      // The console part is the third product: under the cards, on their edges, with the gap of the section.
      const [list, third] = await Promise.all(["#plans .cards", "#plans > .console-part"].map(name =>
        page.locator(name).evaluate(item => item.getBoundingClientRect().toJSON())));
      expect(Math.abs(third.left - list.left)).toBeLessThanOrEqual(1);
      expect(Math.abs(third.right - list.right)).toBeLessThanOrEqual(1);
      expect(Math.abs(third.top - list.bottom - 16)).toBeLessThanOrEqual(1);
      // The phone stays inside its card, with room on both sides.
      const [part, phone] = await Promise.all([".console-part", ".console-part .phone"].map(name =>
        page.locator(name).evaluate(item => item.getBoundingClientRect().toJSON())));
      expect(phone.left - part.left).toBeGreaterThanOrEqual(16);
      expect(part.right - phone.right).toBeGreaterThanOrEqual(16);
      await fits(page, "#plans");
      await fits(page, ".console-part");
    });
  }

  test(`CLI-201 the button of the console part opens /console (${lang})`, async ({ page }) => {
    await open(page, "/", lang);
    await page.locator("#plans .console-part a.button").click();
    await expect(page).toHaveURL(/\/console$/);
  });

  for (const theme of ["light", "dark"] as const) {
    test(`CLI-202 CLI-205 the preview at 320px: one request, four threads, another account (${lang}, ${theme})`, async ({ page }) => {
      const asked: string[] = [];
      await page.setViewportSize({ width: 320, height: 740 });
      await open(page, "/showcase", lang, theme);
      await page.locator("button.jump").click();
      await expect(page.locator(".from-dalan h2")).toBeInViewport();
      await expect(page.locator(".from-dalan")).toBeFocused();
      const demo = page.locator(".console-demo");
      await demo.scrollIntoViewIfNeeded();
      page.on("request", request => { if (request.url().includes("/api/")) asked.push(request.url()); });
      await demo.getByRole("button", { name: w.send }).click();
      const states = demo.locator(".console-ref .console-state");
      await expect(states).toHaveText([w.working, w.working, w.working, w.blocked]);
      // The steps start on the edge of their title; the two buttons of a row have one shape.
      const starts = await demo.locator(".console-thread :is(.console-thread-head, .console-steps li:first-child)").evaluateAll((items, rtl) =>
        items.map(item => Math.round(item.getBoundingClientRect()[rtl ? "right" : "left"])), lang === "fa");
      expect(new Set(starts).size).toBe(1);
      const shapes = await demo.locator(".console-chat .row button:visible").evaluateAll(items =>
        items.map(item => `${getComputedStyle(item).borderRadius} ${item.getBoundingClientRect().height}`));
      expect(shapes).toHaveLength(2);
      expect(new Set(shapes).size).toBe(1);
      for (let i = 0; i < 6; i++) await demo.getByRole("button", { name: w.next }).click();
      await expect(states).toHaveText([w.done, w.done, w.done, w.done]);
      await expect(demo.locator(".console-result")).toBeVisible();
      const account = demo.locator(".console-account");
      await account.click();
      await fits(page, ".from-dalan");
      await demo.locator(".console-account-option").filter({ hasText: w.personal }).click();
      await expect(account).toContainText(w.personal);
      await expect(demo.locator(".console-moved")).toBeVisible();
      await fits(page, ".from-dalan");
      expect(asked).toEqual([]);
    });
  }

  test(`CLI-202 nothing on the screen jumps when the customers' work arrives late (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.addInitScript(() => {
      const seen = window as unknown as { moved: number };
      seen.moved = 0;
      new PerformanceObserver(list => {
        for (const entry of list.getEntries()) seen.moved += (entry as unknown as { value: number }).value;
      }).observe({ type: "layout-shift", buffered: true });
    });
    await page.route("**/built-with-dalan.json", async route => {
      await new Promise(done => setTimeout(done, 800));
      await route.continue();
    });
    await open(page, "/showcase", lang);
    await expect(page.locator(".showcase-catalog .card").first()).toBeVisible();
    await expect(page.locator(".showcase-catalog")).not.toHaveAttribute("aria-busy");
    // Two frames, so the browser has reported the last move.
    await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))));
    expect(await page.evaluate(() => (window as unknown as { moved: number }).moved)).toBeLessThan(0.1);
  });

  test(`CLI-205 the preview works with the keyboard alone, and nothing animates with reduced motion (${lang})`, async ({ page }) => {
    await page.emulateMedia({ reducedMotion: "reduce" });
    await open(page, "/showcase", lang);
    const demo = page.locator(".console-demo");
    await demo.getByRole("button", { name: w.send }).focus();
    await page.keyboard.press("Enter");
    // The focus goes on to the next step, so one key walks the whole story.
    await expect(demo.getByRole("button", { name: w.next })).toBeFocused();
    await page.keyboard.press("Enter");
    await expect(demo.locator(".console-steps li[data-state=done]")).toHaveCount(1);
    await demo.locator(".console-account").focus();
    await page.keyboard.press("Enter");
    await expect(demo.locator(".console-account-option[aria-pressed=true]")).toBeFocused();
    await page.keyboard.press("Escape");
    await expect(demo.locator(".console-accounts")).toBeHidden();
    await expect(demo.locator(".console-account")).toBeFocused();
    await expect(demo.getByRole("status")).toHaveText(/\S/);
    expect(await page.locator(".console-demo").evaluate(element => element.getAnimations({ subtree: true }).length)).toBe(0);
  });
}
