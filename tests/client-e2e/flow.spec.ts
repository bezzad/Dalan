// Rules: CLI-111, CLI-135, CLI-144, CLI-146
// In a real browser, in both languages: the bot and site guides are setup flows. Every step is on the page, numbered;
// the device or library picker changes the commands; the key shows as dots until the eye; the app's state is live.
import { expect, test, type Page } from "@playwright/test";

async function open(page: Page, path: string, lang: "fa" | "en", full = false): Promise<void> {
  await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
  if (full) await page.context().addCookies([{ name: "full", value: "1", url: "http://localhost:4173" }]);
  await page.goto(path);
}

const deviceName = { en: { docker: "Docker", pi: "Raspberry Pi" }, fa: { docker: "Docker", pi: "Raspberry Pi" } };

for (const lang of ["en", "fa"] as const) {
  test(`CLI-111 the site flow: five numbered steps, a device picker, a key behind dots and a waiting box (${lang})`, async ({ page }) => {
    await open(page, "/guide/site", lang);
    const steps = page.locator("ol.flow > li.flow-step");
    await expect(steps).toHaveCount(5);
    await expect(steps.nth(0).locator(".flow-num")).toBeVisible();
    await expect(page.locator("ol.stepper")).toHaveCount(0);
    // Step 1 (CLI-135): a round button per system, named only in its tooltip; Docker builds the image from Dalan itself.
    const os = steps.nth(0).locator(".os-row");
    await os.getByRole("radio", { name: deviceName[lang].docker }).click();
    await expect(os.getByRole("radio", { name: deviceName[lang].docker })).toHaveAttribute("aria-checked", "true");
    await expect(os.getByRole("radio", { name: deviceName[lang].docker })).toHaveAttribute("title", deviceName[lang].docker);
    await expect(steps.nth(0).locator(".pill-line code")).toHaveText("$ docker build -t dalan http://localhost:4173/agent.Dockerfile");
    await os.getByRole("radio", { name: deviceName[lang].pi }).click();
    await expect(steps.nth(0).locator(".pill-line code")).toContainText("install.sh | sh");
    // Kiri has its own mark, so no "…" is left.
    await expect(os.locator(".os-more")).toHaveCount(0);
    await os.getByRole("radio", { name: "Kiri" }).click();
    await expect(os.getByRole("radio", { name: "Kiri" })).toHaveAttribute("aria-checked", "true");
    await expect(steps.nth(0).locator(".pill-line code")).toContainText("kiri build -t dalan");
    // Step 2: the key is made on the page and stays as dots until the eye.
    await steps.nth(1).locator("button.primary").click();
    const login = steps.nth(1).locator(".command-line pre");
    await expect(login).toContainText("dalan login ••••");
    await expect(login).not.toContainText("dalan_testkey123");
    await steps.nth(1).locator("button.eye").click();
    await expect(login).toContainText("dalan login dalan_testkey123");
    // Step 3: waiting while no app is online.
    await expect(steps.nth(2).locator(".waiting")).toBeVisible();
    await expect(steps.nth(2).locator(".waiting .spinner")).toBeVisible();
    // Step 5: the empty traffic table.
    await expect(steps.nth(4).locator(".traffic .empty-row")).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);
  });

  test(`CLI-111 the app comes online: the waiting box shows it, and its requests fill the table (${lang})`, async ({ page }) => {
    await open(page, "/guide/site", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    // CLI-146: the site is followed only once it is chosen.
    await steps.nth(2).locator("select#flow-site").selectOption({ label: "mysite" });
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("mysite", { timeout: 8000 });
    await expect(steps.nth(2).locator(".waiting .spinner")).toHaveCount(0);
    const row = steps.nth(4).locator(".traffic tbody tr").first();
    await expect(row).toContainText("/hello", { timeout: 8000 });
    await expect(row).toContainText("5.6.7.8");
  });

  test(`CLI-146 the site guide: a new name for a builder with no site, an empty field and a list for one with a site (${lang})`, async ({ page }) => {
    await open(page, "/guide/site", lang);
    const steps = page.locator("ol.flow > li.flow-step");
    const name = steps.nth(2).locator("input#flow-site-name");
    const run = steps.nth(2).locator(".command-line pre");
    // No site yet: the name comes from the username, and there is no list.
    await expect(name).toHaveValue("test");
    await expect(run).toHaveText("dalan http 3000 --name test");
    await expect(steps.nth(2).locator("select#flow-site")).toHaveCount(0);
    // A bad name (SITE-02) is never put in the command.
    await name.fill("a_b");
    await expect(run).toHaveText("dalan http 3000 --name <name>");
    await name.fill("Shop");
    await expect(run).toHaveText("dalan http 3000 --name shop");
  });

  test(`CLI-146 the site guide: a new app next to an old one, and an old site only by choice (${lang})`, async ({ page }) => {
    await open(page, "/guide/site", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    const name = steps.nth(2).locator("input#flow-site-name");
    const select = steps.nth(2).locator("select#flow-site");
    const run = steps.nth(2).locator(".command-line pre");
    await expect(select).toHaveValue("");
    await expect(name).toHaveValue("");
    await expect(run).toHaveText("dalan http 3000 --name <name>");
    // A new name: the online mysite is not followed.
    await name.fill("shop");
    await name.press("Enter");
    await expect(run).toHaveText("dalan http 3000 --name shop");
    await expect(select).toHaveValue("");
    await page.waitForTimeout(1000);
    await expect(steps.nth(2).locator(".waiting .spinner")).toBeVisible();
    await expect(steps.nth(4).locator(".traffic .empty-row")).toBeVisible();
    // The old site by choice.
    await select.selectOption({ label: "mysite" });
    await expect(name).toHaveValue("mysite");
    await expect(run).toHaveText("dalan http 3000 --name mysite");
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("mysite", { timeout: 8000 });
  });

  test(`CLI-111 the bot flow: a library picker grouped by language, and the bot comes online (${lang})`, async ({ page }) => {
    await open(page, "/guide/bot", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    await expect(steps).toHaveCount(5);
    await expect(page.locator(".picker-title")).toHaveText(["Python", "Node.js", ".NET"]);
    await page.locator(".picker .pick", { hasText: "grammY" }).click();
    await expect(steps.nth(0).locator(".command-line pre").first()).toHaveText("npm install grammy");
    await expect(steps.nth(0).locator(".code pre")).toContainText("apiRoot: \"http://localhost:4173\"");
    await expect(steps.nth(2).locator(".command-line pre")).toHaveText("node bot.mjs");
    // CLI-144: the bot is followed only once it is chosen.
    await steps.nth(1).locator("button.use-bot").click();
    await steps.nth(1).locator("select#flow-bot").selectOption({ label: "@mofidbot" });
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("@mofidbot", { timeout: 8000 });
    await expect(steps.nth(3).locator(".command-line pre")).toHaveText("http://localhost:4173/@mofidbot");
  });

  test(`CLI-144 the bot guide: no button while the list loads, a new bot on the page, an old bot only by choice (${lang})`, async ({ page }) => {
    const posts: string[] = [];
    page.on("request", request => {
      if (request.method() === "POST" && request.url().includes("/api/builder/bots")) posts.push(new URL(request.url()).pathname);
    });
    // The bot list comes late: until then step 2 has no button the page could move under a click. A service worker's
    // fetch passes by page.route (WebKit), so it is kept out here.
    await page.context().route("**/sw.js", route => route.abort());
    let release: () => void = () => {};
    const late = new Promise<void>(resolve => { release = resolve; });
    await page.route("**/api/builder/bots", async route => {
      if (route.request().method() !== "GET") return route.fallback();
      await late;
      await route.fallback();
    });
    await open(page, "/guide/bot", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    await expect(steps.nth(1).locator(".loading-note")).toBeVisible();
    await expect(steps.nth(1).locator("button")).toHaveCount(0);
    release();
    // No bot is chosen: the create form, no Replace token, and the link has no bot's name.
    await expect(steps.nth(1).locator("input#flow-bot-username")).toBeVisible();
    await expect(steps.nth(1).locator("button.danger")).toHaveCount(0);
    await expect(steps.nth(3).locator(".command-line pre")).toHaveText("http://localhost:4173/@your_bot");
    // An old bot only by choice; its question names it, and No changes nothing.
    await steps.nth(1).locator("button.use-bot").click();
    const select = steps.nth(1).locator("select#flow-bot");
    await expect(select).toHaveValue("");
    await expect(steps.nth(1).locator("button.danger")).toHaveCount(0);
    await select.selectOption({ label: "@mofidbot" });
    await expect(steps.nth(3).locator(".command-line pre")).toHaveText("http://localhost:4173/@mofidbot");
    // CLI-143: Dalan's own box asks, names the bot, and Cancel sends nothing.
    const box = page.locator("dialog.modal.ask");
    await steps.nth(1).locator("button.danger").click();
    await expect(box.locator("p")).toContainText("@mofidbot");
    await box.locator("button[value=no]").click();
    await expect(box).toHaveCount(0);
    expect(posts).toEqual([]);
    await steps.nth(1).locator("button.danger").click();
    await box.locator("button.danger").click();
    await expect(steps.nth(1).locator(".pill-line")).toBeVisible();
    expect(posts).toEqual(["/api/builder/bots/4/token"]);
    // A new bot: made on the page, its token as dots, and no other bot's token replaced.
    posts.length = 0;
    await page.reload();
    await steps.nth(1).locator("input#flow-bot-username").fill("weather_bot");
    await steps.nth(1).locator("input#flow-bot-name").fill("Weather");
    await steps.nth(1).locator("button.primary").click();
    const pill = steps.nth(1).locator(".pill-line code");
    await expect(pill).toContainText("BOT_TOKEN");
    await expect(pill).not.toContainText("7:newbottoken");
    await expect(steps.nth(3).locator(".command-line pre")).toHaveText("http://localhost:4173/@weather_bot");
    expect(posts).toEqual(["/api/builder/bots"]);
  });
}
