// Rules: CLI-26, CLI-184, CLI-68, CLI-135, CLI-103, CLI-104, CLI-105, CLI-106, CLI-107, CLI-109
// In a real browser: the home page in the look of ngrok's (owner, 2026-11-28): one call in the hero, the display font
// served by Dalan, a colour per card, "Try it now" with its install line, the strip, and no sideways scroll on a phone.
import { expect, test, type Page } from "@playwright/test";

async function open(page: Page, lang: "fa" | "en"): Promise<void> {
  await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
  await page.goto("/");
  await expect(page.locator(".hero h2")).toBeVisible();
}

for (const lang of ["en", "fa"] as const) {
  test(`CLI-26 one call in the hero; "Try it now" has the install line and both guides (${lang})`, async ({ page }) => {
    await open(page, lang);
    await expect(page.locator(".hero button, .hero a")).toHaveCount(1);
    // CLI-135: the visitor's system is chosen first (Windows for desktop Chrome, Linux for an iPhone); each system is a
    // round button with its name in the tooltip.
    const line = page.locator("#try .install .pill-line code");
    const windows = await page.evaluate(() => /Windows/.test(navigator.userAgent));
    await expect(page.locator("#try .os-row button[aria-checked=true]")).toHaveAttribute("title", windows ? /Windows|ویندوز/ : /Linux|لینوکس/);
    await page.locator("#try .os-row").getByRole("radio", { name: /Linux|لینوکس/ }).click();
    await expect(line).toHaveText(/^\$ curl -fsSL http:\/\/localhost:\d+\/install\.sh \| sh$/);
    await page.locator("#try .os-row").getByRole("radio", { name: /Windows|ویندوز/ }).click();
    await expect(line).toHaveText(/^> irm http:\/\/localhost:\d+\/install\.ps1 \| iex$/);
    expect(await page.locator("#try a").evaluateAll(links => links.map(a => a.getAttribute("href")))).toEqual(["/guide/site", "/guide/bot"]);
  });

  test(`CLI-103 the hero title is in the display font, served by Dalan, with no sideways scroll (${lang})`, async ({ page }) => {
    await open(page, lang);
    await page.evaluate(() => document.fonts.ready);
    const fonts = await page.evaluate(() => performance.getEntriesByType("resource").map(entry => entry.name).filter(name => name.endsWith(".woff2")));
    const family = await page.locator(".hero h2").evaluate(element => getComputedStyle(element).fontFamily);
    // WebKit writes the names without quotes.
    expect(family).toMatch(/^"?Dalan Serif"?, "?Dalan Naskh"?,/);
    const font = lang === "fa" ? "Dalan Naskh" : "Dalan Serif";
    expect(await page.evaluate(name => document.fonts.check(`600 48px "${name}"`, name === "Dalan Naskh" ? "دالان" : "Dalan"), font)).toBe(true);
    expect(fonts.some(url => url.endsWith(lang === "fa" ? "/fonts/naskh.woff2" : "/fonts/serif.woff2")), fonts.join(" ")).toBe(true);
    for (const url of fonts) expect(new URL(url).origin).toBe(new URL(page.url()).origin);
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  });
}

test("CLI-104 each card has its own colour; hover tints a plan and lights its button", async ({ page, isMobile }) => {
  await open(page, "en");
  const colours = (selector: string) => page.locator(selector).evaluateAll(items => items.map(item => getComputedStyle(item).color));
  const plans = await colours("#plans .badge-icon");
  expect(new Set(plans).size).toBe(3);
  expect(new Set(await colours("#offers .badge-icon")).size).toBe(4);
  test.skip(isMobile, "no hover on a phone");
  const card = page.locator("#plans .product").first();
  const before = await card.evaluate(element => getComputedStyle(element).backgroundImage);
  await card.hover();
  await expect.poll(() => card.evaluate(element => getComputedStyle(element).backgroundImage)).not.toBe(before);
  const button = card.locator("a.button");
  const [bg, text] = await button.evaluate(element => [getComputedStyle(element).backgroundColor, getComputedStyle(document.body).color]);
  expect(bg).toBe(text);
});

test("CLI-105 the strip stands still with reduced motion", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  await open(page, "en");
  expect(await page.locator(".strip .track").evaluate(element => getComputedStyle(element).animationName)).toBe("none");
  await expect(page.locator(".strip ul[aria-hidden]")).toBeHidden();
});

test("CLI-106 the demo types its commands, and each page opened in its browser is a line in the log", async ({ page }) => {
  await open(page, "en");
  await page.locator(".demo").scrollIntoViewIfNeeded();
  const terminal = page.locator(".demo .terminal pre");
  await expect(terminal).toContainText("$ dalan http 3000 --name mysite", { timeout: 10_000 });
  await expect(terminal).toContainText(/Online: http:\/\/mysite\.localhost:\d+ {2}-> {2}http:\/\/localhost:3000/);
  const top = page.locator(".demo .log > div").first();
  await expect(top).toHaveText(/^\[\d\d:\d\d:\d\d\] GET \/ +200$/);
  await page.locator(".browser nav button", { hasText: "Projects" }).click();
  await expect(top).toHaveText(/^\[\d\d:\d\d:\d\d\] GET \/projects +200$/);
  await expect(page.locator(".browser nav button", { hasText: "Projects" })).toHaveAttribute("aria-current", "page");
});

test("CLI-106 with reduced motion the demo is all there at once; in Persian it is a mirror", async ({ page, isMobile }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  await open(page, "fa");
  await expect(page.locator(".demo .log > div")).toHaveCount(1);
  await expect(page.locator(".demo .terminal pre")).toContainText("$ node index.js &");
  test.skip(isMobile, "on a phone the terminal sits under the browser");
  const box = (selector: string) => page.locator(selector).evaluate(element => element.getBoundingClientRect().toJSON());
  const browser = await box(".browser");
  const terminal = await box(".demo .terminal");
  // English has the browser at the left and the terminal at the right corner; Persian the other way.
  expect(terminal.left).toBeLessThan(browser.left);
});

for (const lang of ["en", "fa"] as const) {
  test(`CLI-107 the traffic marches from the visitors down to the computer, and out from the middle of the fork (${lang})`, async ({ page }) => {
    await open(page, lang);
    const names = (selector: string) => page.locator(selector).evaluateAll(items => items.map(item => getComputedStyle(item).animationName));
    const wires = await names("#plans .wire");
    expect(wires.length).toBeGreaterThan(8);
    expect(new Set(wires)).toEqual(new Set(["march-down"]));
    // The half of the fork on the left marches left, the half on the right marches right, in both languages.
    for (const card of await page.locator("#plans .fork").all()) {
      const halves = await card.locator("i").evaluateAll(items => items.map(item => ({ left: item.getBoundingClientRect().left, name: getComputedStyle(item).animationName })));
      const [left, right] = [...halves].sort((a, b) => a.left - b.left);
      expect([left!.name, right!.name]).toEqual(["march-left", "march-right"]);
    }
  });
}

test("CLI-107 with reduced motion the lines stand still", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  await open(page, "en");
  expect(new Set(await page.locator("#plans .wire, #plans .fork i").evaluateAll(items => items.map(item => getComputedStyle(item).animationName)))).toEqual(new Set(["none"]));
});

test("CLI-109 a click anywhere on a plan card opens its guide, with a hand cursor", async ({ page }) => {
  await open(page, "en");
  const card = page.locator("#plans .product").nth(1);
  expect(await card.evaluate(element => getComputedStyle(element).cursor)).toBe("pointer");
  // The picture in the middle of the card, not the button.
  // The link covers the picture, so the click goes to a point, not to the picture's element.
  await card.locator(".hub").scrollIntoViewIfNeeded();
  const hub = (await card.locator(".hub").boundingBox())!;
  await page.mouse.click(hub.x + hub.width / 2, hub.y + hub.height / 2);
  await expect(page).toHaveURL(/\/guide\/site$/);
});

/** CLI-68: the gap from the header's bottom to the plans' label, once the scroll has stopped. */
async function gapBelowHeader(page: Page): Promise<number> {
  let last = -1;
  await expect.poll(async () => {
    const y = await page.evaluate(() => scrollY);
    const still = y === last;
    last = y;
    return still && y > 0;
  }, { intervals: [250] }).toBe(true);
  return page.evaluate(() => document.querySelector("#plans > .label")!.getBoundingClientRect().top - document.querySelector("header.site")!.getBoundingClientRect().bottom);
}

test(`CLI-68 "Get started (free)" stops with the plans below the header, not under it`, async ({ page }) => {
  await open(page, "en");
  await page.locator(".hero button").click();
  expect(await gapBelowHeader(page)).toBeGreaterThanOrEqual(0);
});

test("CLI-68 the address /#plans opens with the plans below the header", async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem("dalan.lang", "en"));
  await page.goto("/#plans");
  await expect(page.locator("#plans > .label")).toBeVisible();
  expect(await gapBelowHeader(page)).toBeGreaterThanOrEqual(0);
});

for (const lang of ["en", "fa"] as const) {
  test(`CLI-184 a products title of two lines stays in the middle on a phone (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 740 });
    await open(page, lang);
    // The middle of the words of each line, not of their box.
    const middles = await page.locator("#plans > .landing-title").evaluate(title => {
      const range = document.createRange();
      range.selectNodeContents(title);
      const box = title.parentElement!.getBoundingClientRect();
      return [...range.getClientRects()].map(line => line.left + line.width / 2 - box.left - box.width / 2);
    });
    expect(middles.length).toBeGreaterThan(1);
    for (const middle of middles) expect(Math.abs(middle)).toBeLessThanOrEqual(1);
  });
}
