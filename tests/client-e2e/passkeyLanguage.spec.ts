// SITE-75, SITE-76: the language button of Dalan's passkey pages, with their real scripts, style and words (server.mjs), in Chromium.
import { test, expect, type Page } from "@playwright/test";

test.skip(({ browserName }) => browserName !== "chromium", "the virtual authenticator is Chromium's (CDP)");

const persian = /[\u0600-\u06ff]/;
const globe = (page: Page) => page.locator("#language");

/** Any script error, and any refusal of the page's policy, fails the test. */
function watch(page: Page): string[] {
  const errors: string[] = [];
  page.on("pageerror", error => errors.push(error.message));
  page.on("console", message => { if (message.type() === "error" && !message.text().startsWith("Failed to load resource")) errors.push(message.text()); });
  return errors;
}

/** The browser refuses the first, automatic try (it wants a tap), then makes the passkey; `asked` counts the windows. */
async function wantsATap(page: Page) {
  const cdp = await page.context().newCDPSession(page);
  await cdp.send("WebAuthn.enable");
  await cdp.send("WebAuthn.addVirtualAuthenticator", { options: {
    protocol: "ctap2", transport: "internal", hasResidentKey: true, hasUserVerification: true, isUserVerified: true, automaticPresenceSimulation: true,
  } });
  await page.addInitScript(() => {
    const real = navigator.credentials.create.bind(navigator.credentials);
    (window as any).asked = 0;
    navigator.credentials.create = options => ++(window as any).asked === 1 ? Promise.reject(new DOMException("tap", "NotAllowedError")) : real(options);
  });
}
const asked = (page: Page) => page.evaluate(() => (window as any).asked as number);

test("SITE-76 the add page changes its language and keeps the token, the typed name and the message", async ({ page }) => {
  const errors = watch(page);
  await wantsATap(page);
  let calls = 0;
  page.on("request", request => { if (request.url().endsWith("/register/options")) calls++; });
  await page.goto("/.dalan/passkey/register?r=%2Fnotes&lang=en#token1");
  await expect(page.locator("#error")).toHaveText("Tap the button above to go on.");
  expect(await page.content()).not.toMatch(persian);
  await expect(globe(page)).toHaveAttribute("title", "Switch to Persian");
  await page.locator("#name").fill("My phone");

  await globe(page).click();
  await expect(page.locator("html")).toHaveAttribute("lang", "fa");
  await expect(page.locator("html")).toHaveAttribute("dir", "rtl");
  await expect(page.locator("h1")).toHaveText("افزودن کلید عبور برای این دستگاه");
  await expect(page.locator("#go")).toHaveText("ساختن کلید عبور");
  await expect(page.locator("#error")).toHaveText("برای ادامه دکمه‌ی بالا را بزنید.");
  await expect(globe(page)).toHaveAttribute("title", "تغییر زبان به انگلیسی");
  await expect(globe(page)).toHaveAttribute("aria-label", "تغییر زبان به انگلیسی");
  await expect(page.locator("#name")).toHaveValue("My phone");
  await expect(page.locator("bdi").first()).toHaveText("Face ID");
  expect(await page.locator("body").innerText()).not.toMatch(/Make the passkey|Name of this device|Tap the button/);
  // No passkey window and no call by surprise.
  expect(await asked(page)).toBe(1);
  expect(calls).toBe(1);

  const sent = page.waitForRequest(request => request.method() === "POST" && request.url().endsWith("/.dalan/passkey/register"));
  await page.locator("#go").click();
  expect((await sent).postDataJSON()).toMatchObject({ token: "token1", name: "My phone" });
  await page.waitForURL("**/passkey-done?by=register");
  expect(errors).toEqual([]);
});

test("SITE-76 an open passkey window stays open and alone", async ({ page }) => {
  await page.addInitScript(() => {
    (window as any).asked = 0;
    navigator.credentials.create = () => { (window as any).asked++; return new Promise(() => {}); };
  });
  await page.goto("/.dalan/passkey/register#token1");
  await expect.poll(() => asked(page)).toBe(1);
  await globe(page).click();
  await expect(page.locator("html")).toHaveAttribute("lang", "fa");
  await expect(page.locator("#go")).toBeDisabled();
  expect(await asked(page)).toBe(1);
});

test("SITE-76 a reload keeps the pressed language, not the one of the link", async ({ page, context }) => {
  await context.addCookies([{ name: "mark", value: "1", url: "http://localhost:4173" }]);
  await page.addInitScript(() => { navigator.credentials.get = () => Promise.reject(new DOMException("no", "NotAllowedError")); });
  await page.goto("/.dalan/passkey?r=%2Fnotes&lang=en");
  await expect(page.locator("#go")).toHaveText("Try again");
  await globe(page).click();
  await expect(page.locator("#go")).toHaveText("دوباره");
  await expect(page).toHaveURL(/\/\.dalan\/passkey\?r=%2Fnotes$/);
  await page.reload();
  await expect(page.locator("html")).toHaveAttribute("lang", "fa");
});

test("SITE-76 the device page keeps its one-time link, the time and the typed code", async ({ page, context }) => {
  await context.grantPermissions(["clipboard-read", "clipboard-write"]);
  const errors = watch(page);
  let made = 0;
  page.on("request", request => { if (request.method() === "POST" && request.url().endsWith("/.dalan/passkey/device")) made++; });
  await page.goto("/.dalan/passkey/device?r=%2F&lang=fa");
  const svg = page.locator("#qr svg");
  await expect(svg).toHaveAttribute("data-lang", "fa");
  const code = await svg.getAttribute("data-code");
  await page.locator("#code").fill("123");
  await globe(page).click();
  await expect(svg).toHaveAttribute("data-lang", "en");
  await expect(svg).toHaveAttribute("data-code", code!);
  await expect(page.locator("#left")).toHaveText(/^4:[0-9]{2}$|^5:00$/);
  await expect(page.locator("#qr")).toHaveAttribute("aria-label", "QR code");
  await expect(page.locator("#code")).toHaveValue("123");
  await page.locator("#copy").click();
  await expect(page.locator("#toast")).toHaveText("The link is copied.");
  expect(await page.evaluate(() => navigator.clipboard.readText())).toMatch(new RegExp(`/register\\?lang=en#token${code}$`));
  expect(made).toBe(1);
  expect(await page.locator("body").innerText()).not.toMatch(persian);
  expect(errors).toEqual([]);
});

test("SITE-76 with no answer the page stays as it is and says so", async ({ page }) => {
  await wantsATap(page);
  await page.goto("/.dalan/passkey/register#token1");
  await expect(page.locator("#error")).toHaveText("Tap the button above to go on.");
  await page.route(url => url.searchParams.has("lang"), route => route.abort());
  await globe(page).click();
  await expect(page.locator("#error")).toHaveText("It did not work. Try again.");
  await expect(page.locator("html")).toHaveAttribute("lang", "en");
  await expect(page.locator("h1")).toHaveText("Add a passkey for this device");
});

for (const lang of ["en", "fa"] as const) for (const theme of ["light", "dark"] as const) for (const width of [320, 390]) {
  test(`SITE-76 the pages fit a phone of ${width}px (${lang}, ${theme})`, async ({ page }) => {
    await page.setViewportSize({ width, height: 844 });
    await page.emulateMedia({ colorScheme: theme });
    await page.addInitScript(() => { navigator.credentials.get = navigator.credentials.create = () => new Promise(() => {}); });
    for (const path of ["", "/register", "/device", "/bot"]) {
      await page.goto(`/.dalan/passkey${path}?lang=${lang}`);
      await page.evaluate(() => document.querySelectorAll("main [hidden]").forEach(node => node.removeAttribute("hidden")));
      const seen = await page.evaluate(() => {
        const words = [...document.querySelectorAll("main button, main a.button")].map(button => {
          const range = document.createRange();
          range.selectNodeContents(button);
          const box = button.getBoundingClientRect(), card = document.querySelector("main")!.getBoundingClientRect();
          return { text: button.textContent, lines: new Set([...range.getClientRects()].filter(rect => rect.width > 0).map(rect => Math.round(rect.top))).size,
            inside: box.left >= card.left && box.right <= card.right };
        });
        const corner = document.getElementById("language")!.getBoundingClientRect(), card = document.querySelector("main")!.getBoundingClientRect();
        const broken = [...document.querySelectorAll("main p bdi:not([dir])")].filter(name => name.getClientRects().length > 1).map(name => name.textContent);
        return { wide: document.documentElement.scrollWidth > innerWidth, broken, words, round: [corner.width, corner.height], gap: card.top - corner.bottom,
          atEnd: document.documentElement.dir === "rtl" ? Math.round(corner.left - card.left) : Math.round(card.right - corner.right) };
      });
      expect(seen.wide, path).toBe(false);
      expect(seen.broken, `${path}: a name like "Face ID" stays on one line`).toEqual([]);
      expect(seen.round, path).toEqual([36, 36]);
      expect(seen.gap, path).toBeGreaterThanOrEqual(8);
      expect(seen.atEnd, path).toBe(0);
      for (const button of seen.words) {
        expect(button.inside, `${path} ${button.text}`).toBe(true);
        if (width === 390) expect(button.lines, `${path} ${button.text}`).toBe(1);
      }
    }
  });
}
