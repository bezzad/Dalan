// Rule: CLI-227
// Rule: CLI-228
import { expect, test, type Page } from "@playwright/test";

import { iconsPath as path, ownerPath, samples } from "./ownerIcons-fixture";

// Keep the mock API in control once WebKit has loaded the page.
test.use({ serviceWorkers: "block" });

// WebKit does not expose a File in request.postDataBuffer(). Inspect the exact bytes passed to fetch.
async function uploaded(page: Page) {
  return Buffer.from(await page.evaluate(async () => Array.from(new Uint8Array(
    await (Reflect.get(window, "iconUpload") as Blob).arrayBuffer()))));
}

const svg = { name: "GitHub Logo (1).svg", mimeType: "image/svg+xml",
  buffer: Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><circle cx="12" cy="12" r="10"/></svg>') };
const icon = { name: "github", tint: true, url: "/button-icons/4/abcdefghijklmnopqrstuv.png" };

async function open(page: Page, lang = "en") {
  await page.context().addCookies([{ name: "full", value: "1", url: "http://localhost:4173" }]);
  await page.addInitScript(lang => {
    localStorage.setItem("dalan.lang", lang);
    localStorage.setItem("dalan.consent", "required");
    const send = window.fetch.bind(window);
    window.fetch = (input, init) => {
      if (init?.method === "PUT" && init.body instanceof Blob) Reflect.set(window, "iconUpload", init.body);
      return send(input, init);
    };
    Object.defineProperty(navigator, "clipboard", { value: { writeText: async (s: string) => sessionStorage.setItem("clip", s) } });
  }, lang);
  await page.goto(ownerPath);
  await expect(page.locator(".bot-head")).toBeVisible();
  const card = page.locator(".button-icons");
  await expect(card.locator("h2")).toHaveText(lang === "en" ? "Button icons" : "آیکون‌های دکمه");
  return card;
}

test("CLI-227 rows, copy, limit, cancel and confirm deletion", async ({ page }) => {
  let deletes = 0;
  await page.route("**" + path, r => r.fulfill({ json: { icons: deletes ? [] : [icon], max: 1, max_kb: 9 } }));
  await page.route("**" + path + "/github", r => {
    expect(r.request().method()).toBe("DELETE");
    deletes++;
    return r.fulfill({ json: { deleted: true } });
  });
  const card = await open(page);
  await expect(card).toContainText("1 of 1");
  await expect(card).toContainText("9 KB");
  await expect(card.locator(".new")).toBeDisabled();
  await expect(card).toContainText("limit");
  await expect(card.locator("li .icon-sample")).toHaveCount(2);
  await card.getByText("Copy", { exact: true }).click();
  expect(JSON.parse((await page.evaluate(() => sessionStorage.getItem("clip")))!)).toEqual({ text: "github", icon: "github" });
  await card.locator("li button.danger").click();
  await page.locator("dialog.ask [value=no]").click();
  expect(deletes).toBe(0);
  await card.locator("li button.danger").click();
  await page.locator("dialog.ask [value=yes]").click();
  await expect(card.locator(".empty")).toBeVisible();
  await expect(card.locator(".new")).toBeEnabled();
  expect(deletes).toBe(1);
});

test("CLI-228 preview, size check before upload, refused file and successful retry", async ({ page }) => {
  const calls: string[] = [];
  await page.route("**" + path, r => r.fulfill({ json: { icons: calls.length > 1 ? [icon] : [], max: 50, max_kb: 50 } }));
  await page.route("**" + path + "/*", r => {
    expect(r.request().method()).toBe("PUT");
    calls.push(r.request().url());
    return calls.length === 1 ? r.fulfill({ status: 400, json: { error: "unsafe_icon" } }) :
      r.fulfill({ status: 201, json: icon });
  });
  const card = await open(page);
  await expect(card).toContainText("0 of 50");
  await card.locator(".new").click();
  const file = card.locator("input[type=file]");
  const name = card.getByRole("textbox");
  await file.setInputFiles({ ...svg, buffer: Buffer.alloc(51201) });
  await expect(card.getByRole("alert")).toContainText(/50 KB|too big/);
  expect(calls).toHaveLength(0);
  await file.setInputFiles(svg);
  await expect(name).toHaveValue("github-logo-1");
  await expect(card.locator("form .icon-sample")).toHaveCount(2);
  await name.fill("github");
  const save = card.locator("button[type=submit]");
  await save.click();
  await expect(card.getByRole("alert")).toContainText("shapes");
  await expect(name).toHaveValue("github");
  expect(await uploaded(page)).toEqual(svg.buffer);
  expect(calls[0]).toMatch(/\/github\?tint=true$/);
  await save.click();
  await expect(card.locator("li")).toContainText("github");
  await expect(card.locator("form")).toHaveCount(0);
});

test("CLI-228 the preview of an outline icon with a class looks like the saved picture", async ({ page }) => {
  await page.route("**" + path, r => r.fulfill({ json: { icons: [], max: 50, max_kb: 50 } }));
  const card = await open(page);
  await card.locator(".new").click();
  await card.locator("input[type=file]").setInputFiles({ ...svg, buffer: Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" ' +
    'class="lucide lucide-circle" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">' +
    '<circle class="ring" cx="12" cy="12" r="10"/></svg>') });
  const ring = card.locator("form .icon-sample circle");
  await expect(ring).toHaveCount(2);
  const strokes = () => ring.evaluateAll(list => list.map(el => getComputedStyle(el).stroke));
  const text = await card.locator("form .icon-sample").evaluateAll(list => list.map(el => getComputedStyle(el).color));
  expect(text[0]).not.toEqual(text[1]);
  expect(await strokes()).toEqual(text);
  // The converter has no page around it: its currentColor is black.
  await card.locator("form").getByText("Own colours").click();
  expect(await strokes()).toEqual(["rgb(0, 0, 0)", "rgb(0, 0, 0)"]);
});

test("CLI-228 a look change sends no file or name, rename asks before PATCH", async ({ page }) => {
  let current = icon;
  const patches: unknown[] = [];
  await page.route("**" + path, r => r.fulfill({ json: { icons: [current], max: 50, max_kb: 50 } }));
  await page.route("**" + path + "/github", r => {
    expect(r.request().method()).toBe("PATCH");
    const patch = r.request().postDataJSON();
    patches.push(patch);
    current = { ...current, ...patch };
    return r.fulfill({ json: current });
  });
  const card = await open(page);
  const edit = card.getByText("Edit", { exact: true });
  const save = card.locator("button[type=submit]");
  await edit.click();
  await card.locator("form").getByText("Own colours").click();
  await save.click();
  await expect(card.locator("li")).toContainText("Own colours");
  expect(patches).toEqual([{ tint: false }]);
  await edit.click();
  await card.getByRole("textbox").fill("gh");
  await save.click();
  await page.locator("dialog.ask [value=no]").click();
  expect(patches).toHaveLength(1);
  await save.click();
  await page.locator("dialog.ask [value=yes]").click();
  await expect(card.locator("li")).toContainText("gh");
  expect(patches).toEqual([{ tint: false }, { name: "gh" }]);
});

test("CLI-228 preview stays inert under the site CSP, PNG replaces only after confirmation", async ({ page }) => {
  const png = await samples(page);
  const hits: string[] = [];
  await page.route("**/unwanted", route => { hits.push("unwanted"); return route.abort(); });
  const uploads: string[] = [];
  await page.route("**" + path + "/star**", r => {
    expect(r.request().method()).toBe("PUT");
    uploads.push(r.request().url());
    return r.fulfill({ json: { ...icon, name: "star" } });
  });
  const card = await open(page);
  await card.locator("li").first().getByText("Edit").click();
  const file = card.locator("input[type=file]");
  await expect(card.locator("form .icon-sample")).toHaveCount(2);
  const unsafe = '<svg xmlns="http://www.w3.org/2000/svg" onload="window.ran=true"><script>window.ran=true</script><image href="/unwanted"/></svg>';
  await file.setInputFiles({ ...svg, buffer: Buffer.from(unsafe) });
  await expect(card.getByRole("alert")).toBeVisible();
  expect(await page.evaluate(() => Reflect.get(window, "ran"))).toBeFalsy();
  await expect(card.locator("form script, form [onload], form image, form iframe, form object")).toHaveCount(0);
  expect(hits).toEqual([]);
  await file.setInputFiles({ name: "new.png", mimeType: "image/png", buffer: png });
  await expect(card.getByRole("textbox")).toHaveValue("star");
  await expect(card.locator("form canvas")).toHaveCount(2);
  const save = card.locator("button[type=submit]");
  await save.click();
  await page.locator("dialog.ask [value=no]").click();
  expect(uploads).toHaveLength(0);
  await save.click();
  await page.locator("dialog.ask [value=yes]").click();
  await expect(card.locator("form")).toHaveCount(0);
  expect(uploads).toHaveLength(1);
  expect(await uploaded(page)).toEqual(png);
  expect(new URL(uploads[0]).searchParams.get("replace")).toBe("true");
});

test("CLI-227 loading and retry are local to the card in Persian", async ({ page }) => {
  let resume!: () => void;
  const wait = new Promise<void>(resolve => { resume = resolve; });
  let calls = 0;
  await page.route("**" + path, async r => {
    await wait;
    return ++calls === 1 ? r.fulfill({ status: 503, json: { error: "failed" } }) :
      r.fulfill({ json: { icons: [], max: 50, max_kb: 50 } });
  });
  const card = await open(page, "fa");
  await expect(card).toHaveAttribute("aria-busy", "true");
  resume();
  await expect(card.getByRole("alert")).toBeVisible();
  await card.getByRole("button").click();
  await expect(card.locator(".empty")).toBeVisible();
  await expect(card).toContainText("۰ از ۵۰");
});
