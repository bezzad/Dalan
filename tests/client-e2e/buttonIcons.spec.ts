// Rules: CLI-229, CLI-230, CLI-231
import { expect, test, type Page } from "@playwright/test";
import { iconChat, logo, picture, star } from "./buttonIcons-fixture";
import { count, green, pixels, svg, textColour } from "./svgIcons-fixture";

test.use({ serviceWorkers: "block" });

async function setup(page: Page) {
  await page.context().addCookies([{ name: "live", value: "1", url: "http://localhost:4173" }]);
  await page.addInitScript(() => localStorage.setItem("dalan.lang", "en"));
  return iconChat(page, "en");
}

test("CLI-229 CLI-231 uploaded icons still show beside message SVGs on both keyboards", async ({ page }) => {
  const server = await setup(page);
  // Both names exist in the uploaded list. Each message overrides a different one.
  server.messages[0]!.icons = { star: svg(green) };
  server.messages[4]!.icons = { logo: svg(green) };
  await page.goto("/@mofidbot");
  const inline = page.locator(".inline .style-success .icon-mask");
  const reply = page.locator(".keys button").first().locator("img.button-icon");
  await expect(inline).toHaveCSS("mask-image", /000000\.png/);
  await expect(reply).toHaveAttribute("src", logo.url);
  for (const key of [page.locator(".inline a"), page.locator(".keys button").nth(1)]) {
    const image = key.locator("img.button-icon");
    await expect(image).toHaveAttribute("src", /^data:image\/svg\+xml,/);
    await expect.poll(async () => count(await pixels(page, image), [0, 160, 80])).toBeGreaterThan(100);
  }
  const ink = await textColour(inline);
  await expect.poll(async () => count(await pixels(page, inline), ink)).toBeGreaterThan(10);
  await expect.poll(async () => count(await pixels(page, reply), [20, 137, 97])).toBeGreaterThan(10);

  // Compare the tested client with /sw.js on the live site without contacting it from CI.
  const worker = await (await page.request.get("/sw.js")).text();
  console.log("CLI-231 client build", /const BUILD = "([0-9a-f]{16})"/.exec(worker)?.[1]);
});

test("CLI-230 actions, names, focus, disabled buttons, busy size and legacy emoji", async ({ page }) => {
  const violations: string[] = [];
  page.on("console", msg => { if (/content security policy/i.test(msg.text())) violations.push(msg.text()); });
  await setup(page);
  await page.route("**/api/bots/4/messages", r => r.fulfill({ json: {
    id: 7, version: 7, text: r.request().postDataJSON().text, from: "user", date: new Date().toISOString() } }));
  await page.route("**/api/bots/4/callbacks", r => r.fulfill({ json: { id: "cb" } }));
  await page.goto("/@mofidbot");
  const saved = page.getByRole("button", { name: "Saved", exact: true });
  await expect(saved.locator(".button-icon")).toBeVisible();
  await expect(saved).toHaveAttribute("title", "Saved");
  await expect(saved).toHaveAttribute("aria-label", "Saved");
  expect(await saved.innerText()).toBe("");
  await expect(page.locator(".keys").getByText("♻️")).toBeVisible();
  await saved.hover();
  await saved.focus();
  await expect(saved).toBeFocused();
  const send = page.waitForRequest(r => r.method() === "POST" && r.url().endsWith("/4/messages"));
  await saved.press("Enter");
  expect((await send).postDataJSON()).toEqual({ text: "Saved" });
  await expect(page.locator(".messages .user").last()).toContainText("Saved");
  const link = page.locator(".inline a");
  await expect(link).toHaveAccessibleName("Shop");
  await expect(link).toHaveAttribute("href", "https://example.test/");
  await expect(link.locator(".link-mark")).toBeVisible();
  await expect(link.locator("img.button-icon")).toHaveAttribute("aria-hidden", "true");
  await page.getByRole("button", { name: "Edit", exact: true }).click();
  await expect(page.locator(".compose textarea")).toHaveValue("@mofidbot order");
  const like = page.getByRole("button", { name: "Like", exact: true });
  const box = await like.boundingBox();
  const press = page.waitForRequest("**/api/bots/4/callbacks");
  await like.click();
  expect((await press).postDataJSON()).toEqual({ message_id: 5, data: "fav" });
  await expect(like).toHaveAttribute("aria-busy", "true");
  await expect(page.locator(".inline .style-danger")).toBeDisabled();
  expect((await like.boundingBox())?.height).toEqual(box?.height);
  expect(violations).toEqual([]);
});

test("CLI-231 status replaces both keyboards, then removes the icon without losing focus or the press", async ({ page }) => {
  await setup(page);
  let version = 1;
  await page.route("**/api/settings", async r => r.fulfill({ json: { ...await (await r.fetch()).json(),
    sync_page_size: 50, status_refresh_seconds: 0.3, press_wait_seconds: 15 } }));
  await page.route("**/api/bots/4/status", r => r.fulfill({ json: { online: true, button_icons_version: version } }));
  await page.route("**/api/bots/4/button-icons", r => r.fulfill({ json: { version,
    icons: version === 3 ? [logo] : [logo, { ...star, url: picture(version === 1 ? 0 : 2) }] } }));
  await page.goto("/@mofidbot");
  const saved = page.locator(".keys button").nth(1);
  const like = page.locator(".inline .style-success");
  for (const key of [like, saved]) await expect(key.locator(".icon-mask")).toHaveCSS("mask-image", /000000\.png/);
  await saved.focus();
  version = 2;
  for (const key of [like, saved]) await expect(key.locator(".icon-mask")).toHaveCSS("mask-image", /222222\.png/);
  version = 3;
  await expect(saved).toHaveText("Saved");
  await expect(like).toHaveText("Like");
  await expect(saved).toBeFocused();
  await expect(like).toBeEnabled();
  await expect(page.locator(".keys .button-icon")).toHaveCount(2);
});

test("CLI-229 never blank while loading, on 404 or on a name belonging to another bot", async ({ page }) => {
  await setup(page);
  const urls: string[] = [];
  await page.route("**/api/bots/4/button-icons", r => r.fulfill({ json: { version: 1,
    icons: [star, { ...logo, url: logo.url.replace("/4/", "/5/") }] } }));
  await page.route("**/button-icons/**", r => { urls.push(r.request().url()); return r.fulfill({ status: 404 }); });
  const failure = page.waitForResponse("**" + star.url);
  await page.goto("/@mofidbot");
  await failure;
  await expect(page.locator(".inline .style-success")).toHaveText("Like");
  await expect(page.locator(".keys button").first()).toHaveText("Orders");
  await expect(page.locator(".button-icon")).toHaveCount(0);
  expect(urls).toHaveLength(1);
  await page.locator(".inline .style-primary").click();
  await expect(page.locator(".compose textarea")).toHaveValue("@mofidbot order");
});

test("CLI-231 back to a visited chat offline, in the same open session", async ({ page }) => {
  await setup(page);
  await page.goto("/@mofidbot");
  await expect(page.locator(".button-icon")).toHaveCount(8);
  await page.evaluate(() => {
    const match = window.matchMedia.bind(window);
    window.matchMedia = query => query === "(display-mode: standalone)" ? match("all") : match(query);
  });
  const navigate = (path: string) => page.evaluate(path => {
    history.pushState(null, "", path);
    window.dispatchEvent(new PopStateEvent("popstate"));
  }, path);
  await navigate("/@pcbot");
  await expect(page.locator(".messages")).toContainText("/start");
  await page.context().setOffline(true);
  await page.route("**/api/**", r => r.abort("internetdisconnected"));
  await navigate("/@mofidbot");
  await expect(page.locator(".button-icon")).toHaveCount(8);
});

test("CLI-231 prune just this bot, logout drops every icon and keeps the shell", async ({ page }) => {
  await setup(page);
  let version = 1;
  await page.route("**/api/settings", async r => r.fulfill({ json: { ...await (await r.fetch()).json(),
    sync_page_size: 50, status_refresh_seconds: 0.3, press_wait_seconds: 15 } }));
  await page.route("**/api/bots/4/status", r => r.fulfill({ json: { online: true, button_icons_version: version } }));
  await page.route("**/api/bots/4/button-icons", r => r.fulfill({ json: { version, icons: [logo, star] } }));
  await page.route("**/api/logout", r => r.fulfill({ status: 204 }));
  await page.goto("/@mofidbot");
  await expect(page.locator(".button-icon")).toHaveCount(8);
  await page.evaluate(async urls => {
    await caches.open("dalan-shell");
    const cache = await caches.open("dalan-button-icons");
    for (const url of urls) await cache.put(url, new Response("png"));
  }, [logo.url, picture(2), picture(2).replace("/4/", "/5/")]);
  // A new list prunes. No reload: WebKit's private test storage does not have to outlive the page.
  version = 2;
  await expect.poll(() => page.evaluate(async () =>
    (await (await caches.open("dalan-button-icons")).keys()).map(r => new URL(r.url).pathname).sort()))
    .toEqual([logo.url, picture(2).replace("/4/", "/5/")]);
  await page.locator("header.bot details.menu.user summary").click();
  await page.getByRole("button", { name: "Log out" }).click();
  await expect.poll(() => page.evaluate(() => caches.has("dalan-button-icons"))).toBe(false);
  expect(await page.evaluate(() => caches.has("dalan-shell"))).toBe(true);
});

test("CLI-229 five, four and three buttons share narrow rows without clipping", async ({ page }) => {
  const server = await setup(page);
  const rows = [5, 4, 3].map(n => Array.from({ length: n }, (_, i) => ({
    icon: i % 2 ? "star" : "logo", icon_only: i !== 0, text: String(i + 1), callback_data: String(i) })));
  server.messages[4].inline_keyboard = rows;
  server.messages[4].text = "OK"; // The bubble is as wide as its content on a computer.
  server.messages[0].reply_keyboard = rows.map(row => row.map(b => b.text));
  server.messages[0].reply_keyboard_options = {
    icons: rows.map(row => row.map(b => b.icon)), icon_only: rows.map(row => row.map(b => b.icon_only)),
  };
  await page.setViewportSize({ width: 320, height: 740 });
  await page.goto("/@mofidbot");
  await expect(page.locator(".button-icon")).toHaveCount(24);
  for (const width of [320, 390, 480, 1280]) {
    await page.setViewportSize({ width, height: 740 });
    const clipped = await page.locator(".row.keys, .row.inline").evaluateAll(rows => rows.flatMap(row => {
      const first = row.firstElementChild!.getBoundingClientRect();
      return Array.from(row.children).filter(key => {
        const rect = key.getBoundingClientRect();
        return Math.abs(first.width - rect.width) > 1 || Math.abs(first.height - rect.height) > 1 ||
          Array.from(key.children).some(child => {
            const box = child.getBoundingClientRect();
            return box.left < rect.left || box.right > rect.right || child.scrollWidth > child.clientWidth + 1;
          });
      }).map(key => key.outerHTML);
    }));
    expect(clipped, `at ${width}px`).toEqual([]);
  }
});

test("CLI-229 three inline buttons keep room for their text after icon removal", async ({ page }) => {
  const server = await setup(page);
  server.messages[4].text = "OK";
  server.messages[4].inline_keyboard = [[
    { text: "پسندیدن", icon: "star", icon_only: true, callback_data: "like" },
    { text: "Refresh", icon: "star", icon_only: true, callback_data: "refresh" },
    { text: "Help", callback_data: "help" },
  ]];
  let removed = false;
  await page.route("**/api/settings", async r => r.fulfill({ json: { ...await (await r.fetch()).json(),
    sync_page_size: 50, status_refresh_seconds: 0.3, press_wait_seconds: 15 } }));
  await page.route("**/api/bots/4/status", r => r.fulfill({ json: { online: true, button_icons_version: removed ? 2 : 1 } }));
  await page.route("**/api/bots/4/button-icons", r => r.fulfill({ json: removed ? { version: 2, icons: [] } : { version: 1, icons: [star] } }));
  await page.goto("/@mofidbot");
  const row = page.locator(".row.inline");
  await expect(row.locator(".button-icon")).toHaveCount(2);
  await page.evaluate(() => document.fonts.ready);
  const widths = [320, 390, 1280];
  const measure = async (width: number) => {
    await page.setViewportSize({ width, height: 740 });
    return row.evaluate(el => el.clientWidth);
  };
  const before = [];
  for (const width of widths) before.push(await measure(width));
  removed = true;
  await expect(row.locator("button")).toHaveText(["پسندیدن", "Refresh", "Help"]);
  for (const [i, width] of widths.entries()) {
    expect(await measure(width)).toBe(before[i]);
    const lines = await row.locator("button").evaluateAll(buttons => buttons.map(button => {
      const range = document.createRange();
      range.selectNodeContents(button);
      return new Set(Array.from(range.getClientRects(), rect => rect.top)).size;
    }));
    expect(lines).toEqual([1, 1, 1]);
  }
});
