// Rules: CLI-209, CLI-210, CLI-211, CLI-212
// The admin's Showcase page in a real browser: the public groups in order, moving and removing, the form of a site with its
// picture, and the admin's own bots. The fake server keeps its own list, like the real one: the answer is what the page draws.
import { expect, test, type Page } from "@playwright/test";
import { fileURLToPath } from "node:url";
import { showcaseListed } from "./showcase-fixture.mjs";

// The app's service worker would send some calls past page.route.
test.use({ serviceWorkers: "block" });

const address = "/dashboard/admin/showcase";
const picture = fileURLToPath(new URL("../../client/public/icons/icon-512.png", import.meta.url));
const words = {
  en: { sites: "Sites", games: "Games", bots: "Bots", add: "New site or game", addBot: "Add my bot", saved: "Saved.", notFound: "This passage is closed" },
  fa: { sites: "سایت‌ها", games: "بازی‌ها", bots: "بات‌ها", add: "سایت یا بازی جدید", addBot: "افزودن بات من", saved: "ذخیره شد.", notFound: "این دالان بسته است" },
};

type Call = { method: string; path: string; body: any };

/** Opens the page as an admin over a list this test may change. `refuse` answers the next change with an error. */
async function open(page: Page, lang: "en" | "fa" = "en", width = 1280) {
  const list = structuredClone(showcaseListed);
  const calls: Call[] = [];
  const server = { list, calls, refuse: null as null | [number, string] };
  await page.route("**/api/admin/showcase/**", async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname.replace("/api/admin/showcase/", "");
    if (request.method() === "GET") return route.fulfill({ json: list });
    const body = request.postData() ? request.postDataJSON() : null;
    calls.push({ method: request.method(), path, body });
    if (server.refuse) {
      const [status, error] = server.refuse;
      server.refuse = null;
      return route.fulfill({ status, json: { error, message: "Refused." } });
    }
    const [what, id, move] = path.split("/");
    if (move) {
      const all: any[] = what === "bots" ? list.bots : list.entries;
      const at = all.findIndex(each => each.id === Number(id));
      const same = all.map((each, index) => index).filter(index => all[index].kind === all[at].kind);
      const to = same[same.indexOf(at) + (body.up ? -1 : 1)];
      if (to !== undefined) [all[at], all[to]] = [all[to], all[at]];
    } else if (request.method() === "DELETE") list.entries = list.entries.filter((each: any) => each.id !== Number(id));
    else if (what === "entries" && id) Object.assign(list.entries.find((each: any) => each.id === Number(id)), { fa: body.fa, en: body.en, address: body.address });
    else if (what === "entries") list.entries.push({ ...body, id: 9, picture: "/api/public/showcase/1/picture?v=1" });
    else if (what === "bots") {
      list.bots.push({ ...list.own_bots[0], description: body.description, category: body.category });
      list.own_bots = [];
    } else {
      list.bots = list.bots.filter((each: any) => each.id !== Number(what));
      return route.fulfill({ status: 204, body: "" });
    }
    return route.fulfill({ json: list });
  });
  await page.setViewportSize({ width, height: 844 });
  await page.addInitScript(value => {
    localStorage.setItem("dalan.lang", value);
    localStorage.setItem("dalan.consent", "required");
  }, lang);
  await page.context().addCookies([{ name: "persona", value: "admin", url: "http://localhost:4173" }]);
  await page.goto(address);
  await expect(page.locator(".showcase-group .rows li").first()).toBeVisible();
  return server;
}

const names = (page: Page, group: string) => page.locator(`.showcase-${group}-admin .rows li .who strong`);

for (const lang of ["en", "fa"] as const) {
  test(`CLI-209 the public groups in the public order, each row with its actions (${lang})`, async ({ page }) => {
    await open(page, lang);
    const w = words[lang];
    await expect(page.locator(".showcase-group h3")).toHaveText([w.sites, w.games, w.bots]);
    await expect(names(page, "sites")).toHaveText(["Levelwise", lang === "fa" ? "هوبرتوس پیلاتس" : "Hubertus Pilates"]);
    await expect(names(page, "games")).toHaveText([lang === "fa" ? "والورینز" : "Valorians Legend"]);
    await expect(names(page, "bots")).toHaveText(["Weather", "Word game", "News"]);
    const site = page.locator(".showcase-sites-admin li").first();
    await expect(site).toContainText("levelwise.dalans.ir");
    await expect(site.locator("img")).toHaveAttribute("src", "/api/public/showcase/1/picture?v=1");
    await expect(site.locator("[data-act]")).toHaveCount(4);
    // A Latin name in Persian starts on the same edge as the address under it.
    const edges = await site.locator(".who bdi").evaluateAll(all => all.map(each => {
      const box = each.getBoundingClientRect();
      return getComputedStyle(document.body).direction === "rtl" ? box.right : box.left;
    }));
    expect(Math.abs(edges[0]! - edges[1]!)).toBeLessThanOrEqual(1);
    const bot = page.locator(".showcase-bots-admin li").nth(1);
    await expect(bot).toContainText("@wordgamebot");
    await expect(bot.locator(".badge.off")).toHaveCount(1);
    await expect(bot.locator("[data-act]")).toHaveCount(3);
    for (const button of await page.locator("[data-act=up], [data-act=down]").all()) await expect(button).toHaveAttribute("aria-label", /\S{2}/);
  });

  for (const width of [320, 390]) {
    test(`CLI-209 the list and both forms fit a phone (${lang}, ${width})`, async ({ page }) => {
      await open(page, lang, width);
      const fits = () => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth &&
        [...document.querySelectorAll(".admin *")].every(each => each.getBoundingClientRect().right <= innerWidth + 1 && each.getBoundingClientRect().left >= -1));
      expect(await fits()).toBe(true);
      await page.getByRole("button", { name: words[lang].add }).click();
      await expect(page.locator(".showcase-form")).toBeVisible();
      expect(await fits()).toBe(true);
      await page.getByRole("button", { name: words[lang].addBot }).click();
      await expect(page.locator(".showcase-form select")).toHaveCount(2);
      expect(await fits()).toBe(true);
    });
  }
}

test("CLI-209 anyone but an admin gets Not found", async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem("dalan.lang", "en"));
  await page.context().addCookies([{ name: "persona", value: "member", url: "http://localhost:4173" }]);
  await page.goto(address);
  await expect(page.locator("h2.head")).toHaveText(words.en.notFound);
  await expect(page.locator(".showcase-group")).toHaveCount(0);
});

test("CLI-210 down with the keyboard: saved at once, a toast, and the focus stays on the row", async ({ page }) => {
  const server = await open(page);
  const rows = page.locator(".showcase-sites-admin li");
  await expect(rows.first().locator("[data-act=up]")).toBeDisabled();
  await expect(rows.last().locator("[data-act=down]")).toBeDisabled();
  await rows.first().locator("[data-act=down]").focus();
  await page.keyboard.press("Enter");
  await expect(names(page, "sites")).toHaveText(["Hubertus Pilates", "Levelwise"]);
  await expect(page.locator(".toast")).toContainText(words.en.saved);
  expect(server.calls).toEqual([{ method: "POST", path: "entries/1/move", body: { up: false } }]);
  // Down is off now, so the focus is on the row's other button.
  await expect(rows.last().locator("[data-act=up]")).toBeFocused();

  await page.locator(".showcase-bots-admin li").last().locator("[data-act=up]").click();
  await expect(names(page, "bots")).toHaveText(["Weather", "News", "Word game"]);
  await expect(page.locator(".showcase-bots-admin li").nth(1).locator("[data-act=up]")).toBeFocused();
  expect(server.calls[1]).toEqual({ method: "POST", path: "bots/43/move", body: { up: true } });
});

test("CLI-210 remove asks first; a bot is refused as in the review", async ({ page }) => {
  const server = await open(page);
  const box = page.locator("dialog.modal.ask");
  const remove = page.locator(".showcase-sites-admin li").last().locator("[data-act=remove]");
  await remove.click();
  await expect(box).toContainText("Hubertus Pilates");
  await page.keyboard.press("Escape");
  await expect(box).toHaveCount(0);
  expect(server.calls).toEqual([]);
  await remove.click();
  await box.locator("button.danger").click();
  await expect(names(page, "sites")).toHaveText(["Levelwise"]);
  await page.locator(".showcase-bots-admin li").first().locator("[data-act=remove]").click();
  await box.locator("button.danger").click();
  await expect(names(page, "bots")).toHaveText(["Word game", "News"]);
  expect(server.calls).toEqual([
    { method: "DELETE", path: "entries/2", body: null }, { method: "POST", path: "41", body: { approve: false } }]);
});

test("CLI-210 an entry another admin removed: the page says so and draws the fresh list", async ({ page }) => {
  const server = await open(page);
  server.list.entries = server.list.entries.filter((each: any) => each.id !== 1);
  server.refuse = [404, "showcase_not_found"];
  await page.locator(".showcase-sites-admin li").first().locator("[data-act=down]").click();
  await expect(page.locator(".toast.error")).toBeVisible();
  await expect(names(page, "sites")).toHaveText(["Hubertus Pilates"]);
});

async function fill(page: Page) {
  const form = page.locator(".showcase-form");
  await form.locator("[name=address]").fill("https://shop.example.ir");
  for (const lang of ["fa", "en"]) for (const part of ["name", "line", "alt"])
    await form.locator(`[name=${lang}_${part}]`).fill(`${part} ${lang}`);
  return form;
}

test("CLI-211 a new site: the picture is drawn again at 1088 by 600, sent once, and the site is last", async ({ page }) => {
  const server = await open(page);
  await page.getByRole("button", { name: words.en.add }).click();
  const form = await fill(page);
  const chooser = page.waitForEvent("filechooser");
  await form.getByRole("button", { name: "Choose a picture" }).click();
  await (await chooser).setFiles(picture);
  await expect(form.locator("canvas")).toBeVisible();
  await form.locator("button[type=submit]").click();
  await expect(form).toHaveCount(0);
  await expect(names(page, "sites")).toHaveText(["Levelwise", "Hubertus Pilates", "name en"]);
  await expect(page.locator(".toast.ok")).toBeVisible();
  expect(server.calls).toHaveLength(1);
  const sent = server.calls[0]!.body;
  expect(sent).toMatchObject({ kind: "site", address: "https://shop.example.ir",
    fa: { name: "name fa", line: "line fa", alt: "alt fa" }, en: { name: "name en", line: "line en", alt: "alt en" } });
  const size = await page.evaluate(async base64 => {
    const bitmap = await createImageBitmap(new Blob([Uint8Array.from(atob(base64), c => c.charCodeAt(0))]));
    return [bitmap.width, bitmap.height];
  }, sent.picture as string);
  expect(size).toEqual([1088, 600]);
});

test("CLI-211 a refused address keeps the form; a file that is no picture is told at once", async ({ page }) => {
  const server = await open(page);
  await page.getByRole("button", { name: words.en.add }).click();
  const form = await fill(page);
  await form.locator("input[type=file]").setInputFiles({ name: "a.png", mimeType: "image/png", buffer: Buffer.from("no picture") });
  await expect(page.locator(".toast.error")).toContainText("PNG");
  await form.locator("input[type=file]").setInputFiles(picture);
  await expect(form.locator("canvas")).toBeVisible();
  server.refuse = [400, "bad_site_address"];
  await form.locator("button[type=submit]").click();
  await expect(page.locator(".toast.error").last()).toContainText("https");
  await expect(form.locator("[name=address]")).toHaveValue("https://shop.example.ir");
  await expect(form.locator("[name=fa_line]")).toHaveValue("line fa");
  await expect(form.locator("canvas")).toBeVisible();
});

test("CLI-211 edit opens the form with the entry's values and keeps its picture", async ({ page }) => {
  const server = await open(page);
  await page.locator(".showcase-games-admin [data-act=edit]").click();
  const form = page.locator(".showcase-form");
  await expect(form.locator("[name=address]")).toHaveValue("https://valorians.ir");
  await expect(form.locator("[name=kind]")).toHaveValue("game");
  await expect(form.locator("[name=en_name]")).toHaveValue("Valorians Legend");
  await expect(form.locator("img")).toHaveAttribute("src", "/api/public/showcase/3/picture?v=1");
  await form.locator("[name=en_name]").fill("Valorians");
  await form.locator("button[type=submit]").click();
  await expect(names(page, "games")).toHaveText(["Valorians"]);
  expect(server.calls[0]).toMatchObject({ method: "PUT", path: "entries/3" });
  expect(server.calls[0]!.body.picture ?? null).toBeNull();
});

test("CLI-212 only the admin's own public bots can be added; with none left the page says so", async ({ page }) => {
  const server = await open(page);
  await page.getByRole("button", { name: words.en.addBot }).click();
  const form = page.locator(".showcase-form");
  await expect(form.locator("[name=bot] option")).toHaveText(["Prices (@pricesbot)"]);
  await form.locator("[name=description]").fill("Prices of the day");
  await form.locator("[name=category]").selectOption("tools");
  await form.locator("button[type=submit]").click();
  await expect(names(page, "bots")).toHaveText(["Weather", "Word game", "News", "Prices"]);
  expect(server.calls[0]).toEqual({ method: "POST", path: "bots", body: { bot_id: 44, description: "Prices of the day", category: "tools" } });

  await page.getByRole("button", { name: words.en.addBot }).click();
  await expect(form.locator("select, button[type=submit]")).toHaveCount(0);
  await expect(form).toContainText("request");
});
