// Rules: CLI-199, CLI-42, CLI-203, CLI-204
// In a real browser: the product page of Dalan Console: its story follows the scroll, it stays still and complete with
// reduced motion, it fits every screen, and it downloads only the pictures of its own language and theme.
import { expect, test, type Page } from "@playwright/test";

async function open(page: Page, lang: "en" | "fa", theme: "light" | "dark" = "light"): Promise<void> {
  await page.addInitScript(([l, t]) => {
    if (sessionStorage.getItem("set")) return;
    sessionStorage.setItem("set", "1");
    localStorage.setItem("dalan.lang", l!);
    localStorage.setItem("dalan.theme", t!);
    localStorage.setItem("dalan.consent", "required");
  }, [lang, theme]);
  await page.context().addCookies([{ name: "guest", value: "1", url: "http://localhost:4173" }]);
  await page.goto("/console");
  await expect(page.locator(".hero h2")).toBeVisible();
}

/** Scrolls through the whole page, so every lazy picture that will be shown is asked for. */
async function walk(page: Page): Promise<void> {
  const height = await page.evaluate(() => document.documentElement.scrollHeight);
  for (let y = 0; y <= height; y += 400) {
    await page.evaluate(top => window.scrollTo({ top, behavior: "instant" }), y);
    await page.waitForTimeout(40);
  }
}

for (const lang of ["en", "fa"] as const) {
  for (const [width, height] of [[320, 740], [390, 844], [740, 360], [768, 1024], [1280, 800]] as const) {
    test(`CLI-199 nothing scrolls sideways at ${width}x${height} (${lang})`, async ({ page }) => {
      await page.setViewportSize({ width, height });
      await open(page, lang);
      await walk(page);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width);
      // No part is cut off at an edge either.
      expect(await page.locator(".content h2, .content h3, .content p, .content li, .content .device, .content a.button").evaluateAll(items => items.filter(item => {
        const box = item.getBoundingClientRect();
        return box.width > 0 && (box.left < -1 || box.right > innerWidth + 1);
      }).map(item => item.className || item.textContent))).toEqual([]);
      // A phone's side button (3px) passes under the header, never beside it.
      const header = (await page.locator("header.site").boundingBox())!;
      expect(await page.locator(".content .device.phone").evaluateAll((phones, [left, right]) => phones.filter(phone => {
        const box = phone.getBoundingClientRect();
        return box.width > 0 && (box.left - 3 < left! || box.right + 3 > right!);
      }).length, [header.x, header.x + header.width])).toBe(0);
    });
  }

  test(`CLI-204 the picture of the story changes in step with the text (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 800 });
    await open(page, lang);
    const steps = page.locator(".story-step");
    await expect(steps).toHaveCount(8);
    const shown = () => steps.evaluateAll(items => items.flatMap((item, i) => getComputedStyle(item.querySelector(".device")!).opacity === "1" ? [i] : []));
    for (const index of [0, 3, 7, 1]) {
      await steps.nth(index).locator(".story-text").evaluate(text => text.scrollIntoView({ block: "center", behavior: "instant" }));
      await expect.poll(shown).toEqual([index]);
      // The phone stands whole on the screen, under the header, beside the text.
      const [phone, header, text] = await Promise.all([steps.nth(index).locator(".device").boundingBox(), page.locator("header.site").boundingBox(), steps.nth(index).locator("h3").boundingBox()]);
      expect(phone!.y).toBeGreaterThanOrEqual(header!.y + header!.height);
      expect(phone!.y + phone!.height).toBeLessThanOrEqual(800);
      if (lang === "en") expect(text!.x + text!.width).toBeLessThanOrEqual(phone!.x);
      else expect(phone!.x + phone!.width).toBeLessThanOrEqual(text!.x);
    }
  });

  test(`CLI-204 with reduced motion every step stands with its own picture, and nothing moves (${lang})`, async ({ page }) => {
    await page.emulateMedia({ reducedMotion: "reduce" });
    await page.setViewportSize({ width: 1280, height: 800 });
    await open(page, lang);
    await expect(page.locator(".story-step")).toHaveCount(8);
    const phones = await page.locator(".story-step .device").evaluateAll(items => items.map(item => {
      const style = getComputedStyle(item);
      return { opacity: style.opacity, position: style.position, top: Math.round(item.getBoundingClientRect().top) };
    }));
    expect(phones.every(phone => phone.opacity === "1" && phone.position !== "sticky")).toBe(true);
    expect(new Set(phones.map(phone => phone.top)).size).toBe(8);
    expect(await page.evaluate(() => document.getAnimations().filter(each => each.playState === "running").length)).toBe(0);
  });

  test(`CLI-42 four links stand in one row with the tools at 760px, for a visitor and a user (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 760, height: 800 });
    for (const guest of [true, false]) {
      await page.context().clearCookies();
      if (guest) await open(page, lang);
      else {
        await page.goto("/console");
        await expect(page.locator("header.site .menu.user")).toBeVisible();
      }
      const links = page.locator("header.site nav.links a");
      await expect(links).toHaveCount(4);
      const boxes = await page.locator("header.site h1 a, header.site nav.links a, header.site .tools > *").evaluateAll(items =>
        items.map(item => item.getBoundingClientRect()).filter(box => box.width > 0).map(box => ({ left: box.left, right: box.right, middle: box.top + box.height / 2 })).sort((a, b) => a.left - b.left));
      for (let i = 1; i < boxes.length; i++) expect(boxes[i]!.left).toBeGreaterThanOrEqual(boxes[i - 1]!.right);
      for (const box of boxes) expect(Math.abs(box.middle - boxes[0]!.middle)).toBeLessThanOrEqual(1);
      expect(boxes[0]!.left).toBeGreaterThanOrEqual(0);
      expect(boxes.at(-1)!.right).toBeLessThanOrEqual(760);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(760);
    }
  });
}

test("CLI-199 only the pictures of the page's language and theme are downloaded, all from this site; the theme button changes them in place", async ({ page }) => {
  const asked: string[] = [];
  page.on("request", request => asked.push(request.url()));
  await page.setViewportSize({ width: 1280, height: 800 });
  await open(page, "fa", "dark");
  await walk(page);
  const pictures = () => asked.filter(url => url.includes("/console-shots/")).map(url => new URL(url).pathname);
  await expect.poll(() => pictures().length).toBeGreaterThanOrEqual(10);
  expect(pictures().filter(path => !path.endsWith("-fa-dark.webp"))).toEqual([]);
  expect(asked.filter(url => new URL(url).origin !== "http://localhost:4173")).toEqual([]);
  // The other theme: another picture, the same place.
  await page.evaluate(() => window.scrollTo({ top: 0, behavior: "instant" }));
  const frame = page.locator(".hero .device").first();
  const before = await frame.boundingBox();
  await page.locator("header.site button.theme").click();
  await expect(frame.locator("img:visible")).toHaveAttribute("src", /-fa-light\.webp$/);
  expect(await frame.boundingBox()).toEqual(before);
});

test("CLI-199 a picture keeps its place before it loads", async ({ page }) => {
  const heights = () => page.locator(".device").evaluateAll(items => items.map(item => Math.round(item.getBoundingClientRect().height)));
  await page.setViewportSize({ width: 390, height: 844 });
  let release = () => {};
  const gate = new Promise<void>(done => { release = done; });
  await page.route("**/console-shots/*.webp", async route => { await gate; await route.continue(); });
  await open(page, "en");
  const empty = await heights();
  expect(empty.length).toBeGreaterThanOrEqual(10);
  release();
  await walk(page);
  await expect.poll(() => page.locator(".device img:visible").evaluateAll(images => images.every(image => (image as HTMLImageElement).naturalWidth > 0))).toBe(true);
  expect(await heights()).toEqual(empty);
});

test("CLI-199 the main call works with the keyboard and opens the guide", async ({ page }) => {
  await open(page, "en");
  const call = page.locator(".hero a.button.primary");
  await expect(call).toBeInViewport();
  await call.focus();
  await page.keyboard.press("Enter");
  await expect(page).toHaveURL(/\/guide\/console$/);
});

test("CLI-203 the browser's title follows the page and the language", async ({ page }) => {
  await open(page, "en");
  await expect(page).toHaveTitle(/^Dalan Console/);
  await page.locator('header.site nav.links a[href="/showcase"]').click();
  await expect(page).toHaveTitle(/Built/);
  await page.goBack();
  await expect(page).toHaveTitle(/^Dalan Console/);
  await page.locator("header.site button.lang").click();
  await expect(page).toHaveTitle(/^کنسول دالان/);
});
