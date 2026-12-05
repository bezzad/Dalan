// Rules: CLI-163, CLI-111, CLI-135, CLI-144, CLI-146, CLI-147, CLI-148, CLI-149, CLI-156, SITE-45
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
    await steps.nth(2).locator(".chooser .choice", { hasText: "mysite" }).click();
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("mysite", { timeout: 8000 });
    await expect(steps.nth(2).locator(".waiting .spinner")).toHaveCount(0);
    const row = steps.nth(4).locator(".traffic tbody tr").first();
    await expect(row).toContainText("/hello", { timeout: 8000 });
    await expect(row).toContainText("5.6.7.8");
  });

  test(`CLI-156 SITE-45 the guide shows only the last 10 requests and has an "All requests" button to the app's page with all of them (${lang})`, async ({ page }) => {
    await open(page, "/guide/site", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    await steps.nth(2).locator(".chooser .choice", { hasText: "mysite" }).click();
    const rows = steps.nth(4).locator(".traffic tbody tr");
    await expect(rows.first()).toContainText("/hello", { timeout: 8000 });
    await expect(rows).toHaveCount(10);
    await expect(rows.last()).toContainText("/page16");
    await steps.nth(4).locator(".see-all button").click();
    await expect(page).toHaveURL(/\/dashboard\/apps\/mysite$/);
    // SITE-45: a page of 20, the newest live on top; Older and Newer move a page.
    const card = page.locator("#requests");
    const all = card.locator(".traffic tbody tr");
    await expect(all.first()).toContainText("/hello", { timeout: 8000 });
    await expect(all).toHaveCount(20);
    await expect(all.last()).toContainText("/page6");
    const newer = card.locator(".pages button").first();
    const older = card.locator(".pages button").last();
    await expect(newer).toBeDisabled();
    await page.waitForTimeout(3500);
    // Asked again, with nothing new: no row twice.
    await expect(all).toHaveCount(20);
    await older.click();
    await expect(all).toHaveCount(5);
    await expect(all.first()).toContainText("/page5");
    await expect(older).toBeDisabled();
    await newer.click();
    await expect(all).toHaveCount(20);
    await expect(all.first()).toContainText("/hello");
    await expect(newer).toBeDisabled();
  });

  test(`CLI-146 the site guide: a new name for a builder with no site, an empty field and a list for one with a site (${lang})`, async ({ page }) => {
    await open(page, "/guide/site", lang);
    const steps = page.locator("ol.flow > li.flow-step");
    const name = steps.nth(2).locator("input#flow-site-name");
    const run = steps.nth(2).locator(".command-line pre");
    // No site yet: the name comes from the username, and there is no list.
    await expect(name).toHaveValue("test");
    await expect(run).toHaveText("dalan http 3000 --name test");
    await expect(steps.nth(2).locator(".chooser")).toHaveCount(0);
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
    const rows = steps.nth(2).locator(".chooser .choice");
    const run = steps.nth(2).locator(".command-line pre");
    // CLI-147: the list first, "New app" last, nothing chosen, no field yet.
    await expect(rows).toHaveCount(2);
    await expect(rows.last()).toHaveClass(/new/);
    await expect(steps.nth(2).locator(".chooser [aria-checked=true]")).toHaveCount(0);
    await expect(name).toHaveCount(0);
    await expect(run).toHaveText("dalan http 3000 --name <name>");
    // A new name: the online mysite is not followed.
    await rows.last().click();
    await expect(name).toBeFocused();
    await name.fill("shop");
    await name.press("Enter");
    await expect(run).toHaveText("dalan http 3000 --name shop");
    await expect(rows.first()).toHaveAttribute("aria-checked", "false");
    await page.waitForTimeout(1000);
    await expect(steps.nth(2).locator(".waiting .spinner")).toBeVisible();
    await expect(steps.nth(4).locator(".traffic .empty-row")).toBeVisible();
    // The old site by choice.
    await rows.first().click();
    await expect(rows.first()).toHaveAttribute("aria-checked", "true");
    await expect(name).toHaveCount(0);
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
    await steps.nth(1).locator(".chooser .choice", { hasText: "@mofidbot" }).click();
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("@mofidbot", { timeout: 8000 });
    await expect(steps.nth(3).locator(".command-line pre")).toHaveText("http://localhost:4173/@mofidbot");
  });

  test(`CLI-163 a bot chosen long after the page opened still gets its tick (${lang})`, async ({ page }) => {
    await open(page, "/guide/bot", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    // The box is not on the page while no bot is chosen; its first asking is over before the builder chooses.
    await page.waitForTimeout(7000);
    await steps.nth(1).locator(".chooser .choice", { hasText: "@mofidbot" }).click();
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("@mofidbot", { timeout: 5000 });
    await expect(steps.nth(2).locator(".waiting .spinner")).toHaveCount(0);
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
    // CLI-147: no bot is chosen: the list with "New bot" last, no form, no Replace token, and the link has no bot's name.
    const rows = steps.nth(1).locator(".chooser .choice");
    await expect(rows).toHaveCount(2);
    await expect(steps.nth(1).locator(".chooser [aria-checked=true]")).toHaveCount(0);
    await expect(steps.nth(1).locator("input#flow-bot-username")).toHaveCount(0);
    await expect(steps.nth(1).locator("button.danger")).toHaveCount(0);
    await expect(steps.nth(3).locator(".command-line pre")).toHaveText("http://localhost:4173/@your_bot");
    // An old bot only by choice; its question names it, and No changes nothing.
    await rows.first().click();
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
    await steps.nth(1).locator(".chooser .choice.new").click();
    await steps.nth(1).locator("input#flow-bot-username").fill("weather_bot");
    await steps.nth(1).locator("input#flow-bot-name").fill("Weather");
    await steps.nth(1).locator("button.primary").click();
    const pill = steps.nth(1).locator(".pill-line code");
    await expect(pill).toContainText("BOT_TOKEN");
    await expect(pill).not.toContainText("7:newbottoken");
    await expect(steps.nth(3).locator(".command-line pre")).toHaveText("http://localhost:4173/@weather_bot");
    expect(posts).toEqual(["/api/builder/bots"]);
    // CLI-147: the new bot joins the list, chosen.
    await expect(steps.nth(1).locator(".chooser .choice[aria-checked=true]")).toContainText("@weather_bot");
  });

  test(`CLI-147 a press in the list never moves the page, and the address chooses a bot or a site (${lang})`, async ({ page }) => {
    await page.setViewportSize({ width: 1000, height: 700 });
    await open(page, "/guide/bot", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    const row = steps.nth(1).locator(".chooser .choice").first();
    await row.scrollIntoViewIfNeeded();
    const before = (await row.boundingBox())!.y;
    for (const target of [row, steps.nth(1).locator(".chooser .choice.new"), row]) {
      await target.click();
      expect(Math.abs((await row.boundingBox())!.y - before)).toBeLessThanOrEqual(1);
    }
    await open(page, "/guide/bot?bot=mofidbot", lang, true);
    await expect(steps.nth(1).locator(".chooser .choice[aria-checked=true]")).toContainText("@mofidbot");
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("@mofidbot", { timeout: 8000 });
    await open(page, "/guide/site?site=mysite", lang, true);
    await expect(steps.nth(2).locator(".chooser .choice[aria-checked=true]")).toContainText("mysite");
    await expect(steps.nth(2).locator(".command-line pre")).toHaveText("dalan http 3000 --name mysite");
  });

  test(`CLI-148 CLI-178 the bot unit uses a private token file and the library's start line (${lang})`, async ({ page }) => {
    await open(page, "/guide/bot", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    await page.locator(".picker .pick", { hasText: "grammY" }).click();
    const boot = steps.nth(4);
    const file = boot.locator(".code pre", { hasText: "EnvironmentFile=" });
    await expect(file).toContainText("EnvironmentFile=%h/.config/my-bot.env");
    await expect(file).toContainText("ExecStart=/usr/bin/env node bot.mjs");
    await steps.nth(1).locator(".chooser .choice.new").click();
    await steps.nth(1).locator("input#flow-bot-username").fill("weather_bot");
    await steps.nth(1).locator("input#flow-bot-name").fill("Weather");
    await steps.nth(1).locator("button.primary").click();
    await expect(boot).not.toContainText("7:newbottoken");
    await expect(boot.locator(".code .eye")).toHaveCount(0);
    await expect(boot.locator(".code pre", { hasText: "--property=Linger" })).toContainText("is-active my-bot.service");
  });

  test(`CLI-149 With AI: three steps, the token line and a prompt with no token; the switch keeps the work (${lang})`, async ({ page }) => {
    await open(page, "/guide/bot", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    await steps.nth(1).locator(".chooser .choice.new").click();
    await steps.nth(1).locator("input#flow-bot-username").fill("weather_bot");
    await steps.nth(1).locator("input#flow-bot-name").fill("Weather");
    await steps.nth(1).locator("button.primary").click();
    await expect(steps.nth(1).locator(".pill-line")).toBeVisible();
    await page.locator(".mode-switch .mode-ai").click();
    await expect(page).toHaveURL(/\/guide\/bot\?mode=ai$/);
    await expect(page.locator(".mode-switch .mode-ai")).toHaveAttribute("aria-checked", "true");
    await expect(steps).toHaveCount(3);
    await expect(steps.nth(0).locator(".chooser .choice[aria-checked=true]")).toContainText("@weather_bot");
    await expect(steps.nth(1).locator(".pill-line code")).toContainText("BOT_TOKEN");
    await expect(steps.nth(1).locator(".pill-line code")).not.toContainText("7:newbottoken");
    const prompt = steps.nth(1).locator(".code.prompt pre");
    await expect(prompt).toContainText("@weather_bot");
    await expect(prompt).toContainText("BOT_TOKEN");
    await expect(prompt).toContainText("http://localhost:4173/llms.txt");
    await expect(prompt).not.toContainText("7:newbottoken");
    await expect(steps.nth(2).locator(".waiting")).toBeVisible();
    // Back to the steps: the bot and its token are still there.
    await page.locator(".mode-switch .mode-steps").click();
    await expect(page).toHaveURL(/\/guide\/bot$/);
    await expect(steps).toHaveCount(5);
    await expect(steps.nth(1).locator(".pill-line")).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);
  });

  test(`CLI-149 With AI for a site: the key in DALAN_KEY and a prompt with the name, never the key (${lang})`, async ({ page }) => {
    await open(page, "/guide/site?mode=ai", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    await expect(steps).toHaveCount(3);
    await expect(steps.nth(1).locator(".code.prompt")).toHaveCount(0);
    await steps.nth(0).locator(".chooser .choice", { hasText: "mysite" }).click();
    await steps.nth(1).locator("button.primary").click();
    await expect(steps.nth(1).locator(".pill-line code")).toContainText("DALAN_KEY");
    await expect(steps.nth(1).locator(".pill-line code")).not.toContainText("dalan_testkey123");
    const prompt = steps.nth(1).locator(".code.prompt pre");
    await expect(prompt).toContainText("--name mysite");
    await expect(prompt).toContainText("DALAN_KEY");
    await expect(prompt).not.toContainText("dalan_testkey123");
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("mysite", { timeout: 8000 });
  });
}
