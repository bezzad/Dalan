// Rules: CLI-101, CLI-102, CLI-111
// In a real browser: Persian is the mirror of English (the column sits at the right edge, never in the middle), and on
// a computer the guide uses the page width: the step names at the start side, the open step beside them.
import { expect, test, type Page } from "@playwright/test";

// The test server (server.mjs) answers the app's /api calls as a logged-in builder with no key and no site.
async function open(page: Page, path: string, lang: "fa" | "en"): Promise<void> {
  await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
  await page.goto(path);
}

/** Left and right of a box, and of the page column (the header). */
const box = (page: Page, selector: string) => page.locator(selector).first().evaluate(element => {
  const r = element.getBoundingClientRect();
  return { left: Math.round(r.left), right: Math.round(r.right), top: Math.round(r.top) };
});

for (const lang of ["en", "fa"] as const) {
  test(`CLI-101 the column starts at the ${lang === "fa" ? "right" : "left"} edge (${lang})`, async ({ page }) => {
    for (const path of ["/faq", "/guide/site"]) {
      await open(page, path, lang);
      await expect(page.locator(path === "/faq" ? ".content > .card" : "ol.flow").first()).toBeVisible();
      const column = await box(page, "header.site");
      const title = await box(page, ".content > h2.title");
      if (lang === "fa") expect(Math.abs(title.right - column.right), path).toBeLessThanOrEqual(2);
      else expect(Math.abs(title.left - column.left), path).toBeLessThanOrEqual(2);
    }
  });
}

test("CLI-102 on a computer the step names are at the start side and the open step is a wide card beside them", async ({ page, isMobile }) => {
  test.skip(isMobile, "a phone keeps the cards one under another");
  for (const lang of ["en", "fa"] as const) {
    await page.setViewportSize({ width: 1440, height: 900 });
    // The login guide is the stepper; the bot and site guides are setup flows (CLI-111).
    await open(page, "/guide/login", lang);
    await expect(page.locator(".step-body")).toBeVisible();
    const column = await box(page, "header.site");
    const name = await box(page, ".step.open .step-head");
    const body = await box(page, ".step-body");
    expect(body.right - body.left, lang).toBeGreaterThan(600);
    if (lang === "fa") expect(name.left, lang).toBeGreaterThan(body.right);
    else expect(name.right, lang).toBeLessThan(body.left);
    expect(Math.max(name.right, body.right) - Math.min(name.left, body.left), lang).toBeGreaterThan(column.right - column.left - 4);
    // Back and Next line up: the same height and the same middle (docs/UI.md).
    await page.locator(".step-body > .row:last-child button.primary").click();
    const back = await page.locator(".step-body > .row:last-child button.back").boundingBox();
    const next = await page.locator(".step-body > .row:last-child button.primary").boundingBox();
    expect(Math.abs(back!.y + back!.height / 2 - (next!.y + next!.height / 2)), lang).toBeLessThanOrEqual(1);
    expect(back!.height, lang).toBe(next!.height);
    // A press on the open name keeps it open: the card beside the list is never empty.
    await page.locator(".step.open .step-head").click();
    await expect(page.locator(".step-body")).toBeVisible();
  }
});

test("CLI-102 on a phone the steps are cards one under another, as wide as the page", async ({ page, isMobile }) => {
  test.skip(!isMobile, "only on a phone");
  await open(page, "/guide/login", "fa");
  await expect(page.locator(".step-body")).toBeVisible();
  const card = await box(page, ".step.open");
  const next = await box(page, ".step.open + .step");
  expect(next.top).toBeGreaterThan(card.top);
  expect(card.right - card.left).toBeGreaterThan((await page.evaluate(() => innerWidth)) - 40);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

for (const [lang, theme, width] of [["fa", "light", 1440], ["en", "dark", 390]] as const) {
  test(`CLI-38 guide cards from the menu use inline headings and readable primary actions (${lang}, ${theme})`, async ({ page }) => {
    await page.setViewportSize({ width, height: 900 });
    await page.emulateMedia({ colorScheme: theme });
    await page.addInitScript(value => localStorage.setItem("dalan.theme", value), theme);
    await open(page, "/", lang);
    if (width < 760) await page.locator("button.burger").click();
    await page.locator(`header nav.${width < 760 ? "sheet" : "links"} a[href="/guide"]`).click();

    const headings = page.locator(".choices article > .card-head");
    await expect(headings).toHaveCount(3);  // CLI-180
    for (const heading of await headings.all()) {
      const icon = await heading.locator(".badge-icon").boundingBox();
      const title = await heading.getByRole("heading", { level: 3 }).boundingBox();
      expect(icon).not.toBeNull();
      expect(title).not.toBeNull();
      expect(Math.abs(icon!.y + icon!.height / 2 - title!.y - title!.height / 2)).toBeLessThan(1);
      if (lang === "fa") expect(title!.x + title!.width).toBeLessThan(icon!.x);
      else expect(icon!.x + icon!.width).toBeLessThan(title!.x);
    }

    const buttons = page.locator(".choices").getByRole("link", { name: lang === "fa" ? "شروع کنید" : "Get started", exact: true });
    await expect(buttons).toHaveCount(3);
    const reference = await page.evaluate(() => {
      const probe = document.createElement("a");
      probe.className = "button primary";
      document.body.append(probe);
      const style = getComputedStyle(probe);
      const colors = [style.color, style.backgroundColor];
      probe.remove();
      return colors;
    });

    for (const [index, path] of ["/guide/bot", "/guide/site", "/guide/console"].entries()) {
      const button = buttons.nth(index);
      await expect(button).toBeVisible();
      await expect(button).toHaveAttribute("href", path);
      expect(await button.evaluate(element => {
        const style = getComputedStyle(element);
        return [style.color, style.backgroundColor];
      })).toEqual(reference);
    }
  });
}

for (const lang of ["fa", "en"] as const) {
  for (const theme of ["light", "dark"] as const) {
    test(`CLI-191 login reference, anchors and examples (${lang}, ${theme})`, async ({ page }) => {
      await page.setViewportSize({ width: 320, height: 700 });
      await page.addInitScript(theme => {
        localStorage.setItem("dalan.theme", theme);
        localStorage.setItem("dalan.consent", "required");
      }, theme);
      await open(page, "/guide/login#policies", lang);
      await expect(page.locator("#policies")).toBeInViewport();
      const links = page.locator(".login-index a.nav");
      await expect(links).toHaveCount(23);
      expect(await links.evaluateAll(items => items.every(a =>
        document.getElementById((a as HTMLAnchorElement).hash.slice(1))?.querySelector("h3")?.textContent === a.textContent))).toBe(true);
      await page.locator('.login-index a[href="#quick-start"]').click();
      const quick = page.locator("#quick-start");
      await expect(quick).toBeInViewport();
      await expect(quick.locator("ol > li")).toHaveCount(6);
      await expect(quick.locator("pre").first()).toContainText("DALAN_ISSUER=");
      await expect(quick.locator("pre").first()).toHaveAttribute("dir", "ltr");
      await expect(quick.locator("button.copy").first()).toBeVisible();
      await expect(quick.locator("tbody").last()).toContainText("invalid_redirect_uri");
      await page.locator('.login-index a[href="#examples"]').click();
      const examples = page.locator("#examples");
      await expect(examples).toBeInViewport();
      const tabs = examples.getByRole("tab");
      await expect(tabs).toHaveCount(5);
      for (const [i, token] of ["createServer", "sessionStorage", "location.origin", "AddOpenIdConnect", "openssl"].entries()) {
        await tabs.nth(i).click();
        await expect(examples.locator("pre[dir=ltr] code")).toContainText(token);
        await expect(examples.locator("button.copy")).toBeVisible();
      }
      for (const [width, height] of [[320, 700], [740, 360], [1440, 900]]) {
        await page.setViewportSize({ width, height });
        expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
      }
    });
  }
}
