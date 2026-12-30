// Rule: CLI-227
// Rule: CLI-228
import { expect, test, type Page } from "@playwright/test";

const path = "/api/builder/bots/4/button-icons";
const svg = { name: "GitHub Logo (1).svg", mimeType: "image/svg+xml",
  buffer: Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><circle cx="12" cy="12" r="10"/></svg>') };
const icon = { name: "github", tint: true, url: "/button-icons/4/abcdefghijklmnopqrstuv.png" };

async function open(page: Page, lang = "en") {
  await page.context().addCookies([{ name: "full", value: "1", url: "http://localhost:4173" }]);
  await page.addInitScript(lang => {
    localStorage.setItem("dalan.lang", lang);
    localStorage.setItem("dalan.consent", "required");
    Object.defineProperty(navigator, "clipboard", { value: { writeText: async (s: string) => sessionStorage.setItem("clip", s) } });
  }, lang);
  await page.goto("/dashboard/bots/mofidbot");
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
    expect(r.request().postDataBuffer()).toEqual(svg.buffer);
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
  expect(calls[0]).toMatch(/\/github\?tint=true$/);
  await save.click();
  await expect(card.locator("li")).toContainText("github");
  await expect(card.locator("form")).toHaveCount(0);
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
