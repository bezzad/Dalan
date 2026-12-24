// Rules: CLI-187, CLI-189, REL-72, SITE-65
import { expect, test, type Page } from "@playwright/test";
import { readFileSync } from "node:fs";

const file = (name: string) => readFileSync(new URL("../../src/Sites/Dalan.Sites/Passkeys/" + name, import.meta.url), "utf8");
const words = JSON.parse(file("texts.json")).en;
const gate = `<html lang="en"><button id="language"></button><p id="error"></p>
<script id="texts" type="application/json">${JSON.stringify({ ...words.script, ...words.bot })}</script><script>${file("language.js")}\n${file("bot.js")}</script>`;
const dashboard = "/dashboard/bots/homebot";
const check = "http://127.0.0.1:4174/.dalan/passkey/bot";
const code = "a".repeat(43);

test.use({ serviceWorkers: "block" });

// Exercise both production scripts across origins. BotPasskeyTests checks the server side of the same return URL.
async function start(page: Page, outcome: "success" | "cancel" | "rejected", legacy = false) {
  const bot = { id: 7, username: "homebot", name: "Home", created_at: "2026-12-01T00:00:00Z",
    online: true, slow: false, last_seen: null, suspended: false, icon_version: 0, showcase: null,
    private: true, site: null, passkey: false, passkey_site: "vault" };
  const saves: unknown[] = [];
  await page.route("**/api/builder/bots", route => route.fulfill({ json: { bots: [bot] } }));
  await page.route("**/api/bots/7/passkey/check", route => {
    expect(route.request().postDataJSON()).toEqual({ for: "settings" });
    return route.fulfill({ json: { url: check + "#start" } });
  });
  await page.route("**/api/bots/7/passkey", route => {
    expect(route.request().method()).toBe("PUT");
    saves.push(route.request().postDataJSON());
    if (outcome !== "success") return route.fulfill({ status: 403, json: { error: "passkey_required" } });
    bot.passkey = true;
    return route.fulfill({ json: { bot, recovery_codes: ["sample"] } });
  });
  await page.goto(dashboard);
  const back = page.url() + (legacy ? "?from=check" : "");
  const callback = legacy ? back.replace("/dashboard/bots/", "/bots/") : back;
  await page.route(url => url.origin + url.pathname === check, route => {
    // CLI-206: the check opens in the language of the dashboard.
    if (route.request().method() === "GET") expect(new URL(route.request().url()).searchParams.get("lang")).toMatch(/^(fa|en)$/);
    if (route.request().method() === "GET")
      return route.fulfill({ contentType: "text/html", body: gate });
    expect(route.request().postDataJSON()).toEqual({ token: "start" });
    if (outcome === "cancel") return route.fulfill({ status: 401, json: { error: "fresh_passkey_required" } });
    return route.fulfill({ json: { url: callback + "#passkey=" + code } });
  });
  await page.route(url => url.pathname === "/.dalan/passkey", route =>
    route.fulfill({ contentType: "text/html", body: "<h1>Confirm</h1>" }));
  const toggle = page.locator("#passkey-7");
  await expect(toggle).toBeEnabled();
  await toggle.click();
  return { toggle, saves, back };
}

for (const lang of ["fa", "en"]) for (const theme of ["light", "dark"]) {
  test(`CLI-187 CLI-189 the saved switch survives reload, recovery codes appear once (${lang}, ${theme})`, async ({ page }) => {
    await page.setViewportSize({ width: theme === "dark" ? 375 : 1280, height: 800 });
    await page.addInitScript(({ lang, theme }) => {
      localStorage.setItem("dalan.lang", lang);
      localStorage.setItem("dalan.theme", theme);
    }, { lang, theme });
    const { toggle, saves, back } = await start(page, "success");
    await expect(toggle).toBeChecked();
    await expect(page).toHaveURL(back);
    await expect(page.locator("ol.recovery")).toBeVisible();
    await page.reload();
    await expect(toggle).toBeChecked();
    await expect(page.locator("ol.recovery")).toHaveCount(0);
    expect(saves).toEqual([{ on: true, code }]);
  });
}

test("CLI-187 the old bot return reaches the dashboard with its query and saves once", async ({ page }) => {
  const { toggle, saves, back } = await start(page, "success", true);
  await expect(page).toHaveURL(back);
  await expect(toggle).toBeChecked();
  await page.reload();
  await expect(toggle).toBeChecked();
  expect(saves).toEqual([{ on: true, code }]);
});

for (const outcome of ["cancel", "rejected"] as const) {
  test(`CLI-187 activation stays off after ${outcome} and reload`, async ({ page }) => {
    const { toggle, saves, back } = await start(page, outcome);
    if (outcome === "cancel") {
      await expect(page.getByText("Confirm", { exact: true })).toBeVisible();
      await page.goBack();
    } else {
      await expect(page.locator(".toast.error")).toBeVisible();
    }
    await expect(page).toHaveURL(back);
    await expect(toggle).toBeEnabled();
    await expect(toggle).not.toBeChecked();
    await expect(page.locator("ol.recovery")).toHaveCount(0);
    await page.reload();
    await expect(toggle).toBeEnabled();
    await expect(toggle).not.toBeChecked();
    await expect(page.locator("ol.recovery")).toHaveCount(0);
    expect(saves).toEqual(outcome === "cancel" ? [] : [{ on: true, code }]);
  });
}
