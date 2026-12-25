// Rules: CLI-192, CLI-197, CLI-213
import { expect, test } from "@playwright/test";
import { builtFixture as item } from "./built-fixture";
import { showcaseEntries, showcaseListed } from "./showcase-fixture.mjs";

// The app's service worker answers the JSON itself, past page.route.
test.use({ serviceWorkers: "block" });

test("CLI-192 a showcase with no published apps only lists bots", async ({ page }) => {
  await page.route("**/built-with-dalan.json", route => route.fulfill({ json: [{ ...item, published: false }] }));
  const response = page.waitForResponse("**/built-with-dalan.json");
  await page.goto("/showcase");
  await response;
  await expect(page.locator(".showcase li").first()).toBeVisible();
  await expect(page.locator(".built")).toHaveCount(0);
});

for (const lang of ["en", "fa"] as const) {
  for (const theme of ["light", "dark"] as const) {
    test(`CLI-192 only published apps with a local logo, linked to a guide section (${lang}, ${theme})`, async ({ page }) => {
      await page.setViewportSize({ width: 320, height: 740 });
      await page.addInitScript(({ lang, theme }) => {
        localStorage.setItem("dalan.lang", lang);
        localStorage.setItem("dalan.theme", theme);
        localStorage.setItem("dalan.consent", "required");
      }, { lang, theme });
      await page.route("**/built-with-dalan.json", route => route.fulfill({ json: [
        { ...item, name: "Draft", published: false }, { ...item, logo: "//other.example/icon" }, item,
      ] }));
      await page.goto("/showcase");
      const cards = page.locator(".built article");
      await expect(cards).toHaveCount(1);
      for (const word of [item.name, ...Object.values(item[lang]), item.account, item.method]) await expect(cards).toContainText(word);
      await expect(cards.locator("img")).toHaveAttribute("src", item.logo);
      const site = cards.locator("a.button.out");
      await expect(site).toHaveAttribute("href", "https://" + item.host);
      await expect(site).toHaveAttribute("target", "_blank");
      await expect(site).toHaveAttribute("rel", "noopener noreferrer");
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
      const docs = cards.locator("a.button:not(.out)");
      await expect(docs).toHaveAttribute("href", "/guide/login#policies");
      await docs.click();
      await expect(page.locator("#policies")).toBeInViewport();
    });
  }
}

for (const lang of ["en", "fa"]) for (const theme of ["light", "dark"]) {
  test(`CLI-197 public sites are distinct from sign-in apps and bots (${lang}, ${theme})`, async ({ page }) => {
    await page.addInitScript(({ lang, theme }) => {
      localStorage.setItem("dalan.lang", lang);
      localStorage.setItem("dalan.theme", theme);
    }, { lang, theme });
    await page.goto("/showcase");
    await expect(page.locator(".showcase li").first()).toBeVisible();
    const sites = page.locator(".showcase-sites");
    await expect(sites).toHaveCount(1);
    await expect(sites.locator("h2")).toHaveText(lang === "fa" ? "سایت‌ها" : "Sites");
    for (const [host, name] of [
      ["levelwise.dalans.ir", "Levelwise"],
      ["hubertuspilates.ir", lang === "fa" ? "هوبرتوس پیلاتس" : "Hubertus Pilates"],
    ]) {
      const card = sites.locator("article").filter({ has: page.locator(`a[href="https://${host}"]`) });
      await expect(card.locator("h3")).toHaveText(name);
      await expect(card.locator(".label, .badge")).toHaveCount(0);
      await expect(card.locator("p")).toHaveCount(1);
      await expect(card).not.toContainText(/دالان|\bDalan\b/i);
      await expect(card.locator("a")).toHaveCount(1);
      const button = card.locator("a.button.out");
      await expect(button).toHaveAttribute("target", "_blank");
      await expect(button).toHaveAttribute("rel", "noopener noreferrer");
      const image = card.locator("img");
      await expect(image).toHaveAttribute("src", /^\/api\/public\/showcase\/\d+\/picture\?v=\d+(&lang=(fa|en))?$/);
      await expect(image).toHaveAttribute("alt", /\S/);
      expect(await image.evaluate(async (img: HTMLImageElement) => {
        await img.decode();
        return img.naturalWidth === Number(img.getAttribute("width")) && img.naturalHeight === Number(img.getAttribute("height"));
      })).toBe(true);
    }
    await page.setViewportSize({ width: 320, height: 740 });
    expect(await page.locator(".showcase-sites").evaluate(el => el.scrollWidth <= el.clientWidth && document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  });
}

test("CLI-197 a foreign picture or a bad address is not drawn; sign-in apps and bots stay", async ({ page }) => {
  const [site] = showcaseEntries;
  await page.route("**/api/public/showcase", route => route.fulfill({ json: { entries: [
    { ...site, fa: { ...site.fa, picture: "//other.example/image.webp" }, en: { ...site.en, picture: "//other.example/image.webp" } }, { ...site, address: "javascript:alert(1)" }, { ...site, address: "http://plain.example" },
  ] } }));
  await page.route("**/built-with-dalan.json", route => route.fulfill({ json: [item] }));
  await page.goto("/showcase");
  await expect(page.locator(".built article")).toHaveCount(1);
  await expect(page.locator(".showcase li").first()).toBeVisible();
  await expect(page.locator(".showcase-sites")).toHaveCount(0);
});

test("CLI-197 the cards follow the server's order, and a text is never HTML", async ({ page }) => {
  const [first, second] = showcaseEntries;
  const markup = "<img src=x onerror=alert(1)><b>Name</b>";
  await page.addInitScript(() => localStorage.setItem("dalan.lang", "en"));
  await page.route("**/api/public/showcase", route => route.fulfill({ json: { entries: [
    { ...second, en: { ...second.en, name: markup, line: markup } }, first,
  ] } }));
  await page.goto("/showcase");
  const cards = page.locator(".showcase-sites article");
  await expect(cards.locator("h3")).toHaveText([markup, first.en.name]);
  await expect(cards.first().locator("img")).toHaveCount(1);
  await expect(cards.locator("h3 b, p b")).toHaveCount(0);
});

for (const lang of ["en", "fa"] as const) {
  test(`CLI-28 CLI-197 the showcase title, header link and game card (${lang})`, async ({ page }) => {
    await page.addInitScript(value => {
      localStorage.setItem("dalan.lang", value);
      localStorage.setItem("dalan.consent", "required");
    }, lang);
    await page.setViewportSize({ width: 760, height: 740 });
    await page.goto("/showcase");
    const fa = lang === "fa";
    await expect(page.locator("h2.title")).toHaveText(fa ? "نمونه‌کارهای مشتریان ما" : "Built by our customers");
    const header = page.locator("header.site");
    await expect(header.locator('a.nav[href="/showcase"]').filter({ visible: true })).toHaveText(fa ? "نمونه‌کارها" : "Showcase");
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    expect((await header.boundingBox())!.height).toBeLessThan(90);
    const games = page.locator(".showcase-games");
    await expect(games.locator("h2")).toHaveText(fa ? "بازی‌ها" : "Games");
    const card = games.locator("article");
    await expect(card).toHaveCount(1);
    await expect(card.locator(".label, .badge")).toHaveCount(0);
    await expect(card.locator("img")).toHaveAttribute("src", `/api/public/showcase/3/picture?v=2&lang=${lang}`);
    const play = card.locator("a.button.out");
    await expect(play).toHaveText(fa ? "شروع بازی" : "Play");
    await expect(play).toHaveAttribute("href", "https://valorians.ir");
    await expect(play).toHaveAttribute("rel", "noopener noreferrer");
    await page.setViewportSize({ width: 320, height: 740 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  });
}

/** The address and the text of a picture, and that it is loaded. */
const shown = (image: import("@playwright/test").Locator) => image.evaluate(async (img: HTMLImageElement) => {
  await img.decode();
  return { src: img.getAttribute("src"), alt: img.alt };
});

for (const width of [390, 1280]) {
  test(`CLI-213 each language has its picture and text, and switching the language moves nothing (${width})`, async ({ page }) => {
    await page.setViewportSize({ width, height: 844 });
    await page.addInitScript(() => localStorage.setItem("dalan.lang", "fa"));
    await page.goto("/showcase");
    const [levelwise, hubertus, valorians] = showcaseEntries;
    const image = (group: string, at = 0) => page.locator(`.showcase-${group} img`).nth(at);
    const see = async (lang: "fa" | "en") => {
      await expect(page.locator("html")).toHaveAttribute("lang", lang);
      expect(await shown(image("sites"))).toEqual({ src: `/api/public/showcase/1/picture?v=2&lang=${lang}`, alt: levelwise[lang].alt });
      expect(await shown(image("games"))).toEqual({ src: `/api/public/showcase/3/picture?v=2&lang=${lang}`, alt: valorians[lang].alt });
      // One picture for both languages, with the text of the page's language.
      expect(await shown(image("sites", 1))).toEqual({ src: "/api/public/showcase/2/picture?v=1", alt: hubertus[lang].alt });
      const box = (await image("sites").boundingBox())!;
      return [Math.round(box.width), Math.round(box.height)];
    };
    const before = await see("fa");
    await page.locator("header.site button.lang").click();
    expect(await see("en")).toEqual(before);
    expect(Math.abs(before[1]! - before[0]! * 600 / 1088)).toBeLessThanOrEqual(2);
  });
}

test("CLI-213 the picture keeps its room before it is loaded", async ({ page }) => {
  await page.route("**/api/public/showcase/*/picture*", route => route.abort());
  await page.goto("/showcase");
  const box = (await page.locator(".showcase-sites img").first().boundingBox())!;
  expect(Math.abs(box.height - box.width * 600 / 1088)).toBeLessThanOrEqual(2);
});

for (const lang of ["fa", "en"] as const) {
  test(`CLI-213 a bot shows the picture of the page's language, else its icon or first letter (${lang})`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
    const [weather, , news] = showcaseListed.bots;
    await page.route("**/api/showcase?*", route => route.fulfill({ json: { categories: ["tools"], bots: [
      weather, news, { ...news, id: 45, name: "Foreign", fa: { picture: "//other.example/a.png", alt: "x" }, en: { picture: "//other.example/a.png", alt: "x" } },
    ] } }));
    await page.goto("/showcase");
    const faces = page.locator(".bots.showcase .avatar");
    await expect(faces).toHaveCount(3);
    await expect(faces.nth(0)).toHaveText("W");
    await expect(faces.nth(2)).toHaveText("F");
    expect(await shown(faces.nth(1))).toEqual({ src: `/api/showcase/43/picture?v=1&lang=${lang}`, alt: news[lang].alt });
    const size = async (at: number) => { const box = (await faces.nth(at).boundingBox())!; return [box.width, box.height]; };
    expect(await size(1)).toEqual(await size(0));
  });
}
