// Rules: CLI-164, CLI-110, CLI-140, CLI-148, CLI-150, CLI-162
// In a real browser, in both languages: the dashboard's list pages show the empty state (icon, title, text, "New …" and
// Documentation) with nothing in them, the two actions over the list with items, and a bot's page has no run guide.
import { expect, test, type Page } from "@playwright/test";

async function open(page: Page, path: string, lang: "fa" | "en", full: boolean): Promise<void> {
  await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
  if (full) await page.context().addCookies([{ name: "full", value: "1", url: "http://localhost:4173" }]);
  await page.goto(path);
}

const words = {
  en: { newBot: "New bot", newApp: "New app", newKey: "New key", docs: "Documentation" },
  fa: { newBot: "بات جدید", newApp: "برنامه‌ی جدید", newKey: "کلید جدید", docs: "مستندات" },
};

for (const lang of ["en", "fa"] as const) {
  const w = words[lang];

  test(`CLI-110 an empty list is one empty state with New and Documentation (${lang})`, async ({ page }) => {
    for (const [path, action] of [["/dashboard/bots", w.newBot], ["/dashboard/apps", w.newApp], ["/dashboard/keys", w.newKey]] as const) {
      await open(page, path, lang, false);
      const empty = page.locator(".empty-state");
      await expect(empty, path).toBeVisible();
      await expect(empty.locator(".empty-icon svg"), path).toBeVisible();
      await expect(empty.locator("h2"), path).not.toBeEmpty();
      await expect(empty.locator("button.primary.new"), path).toHaveText(action);
      await expect(empty.locator(".menu.docs summary"), path).toHaveText(w.docs);
      // No guide on the page: no step titles, no install line, no code tabs.
      await expect(page.locator(".app-guide, .os-tabs, section.guide"), path).toHaveCount(0);
      await expect(page.getByText("install.sh"), path).toHaveCount(0);
      // The empty state starts at the language's side (CLI-101): its title and its button share the start edge.
      const title = (await empty.locator("h2").boundingBox())!;
      const button = (await empty.locator("button.primary.new").boundingBox())!;
      if (lang === "fa") expect(Math.abs(title.x + title.width - (button.x + button.width)), path).toBeLessThanOrEqual(6);
      else expect(Math.abs(title.x - button.x), path).toBeLessThanOrEqual(6);
      // No sideways scroll.
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1), path).toBe(true);
    }
  });

  test(`CLI-110 Documentation opens a menu of the public guides, and New bot opens the create form (${lang})`, async ({ page }) => {
    await open(page, "/dashboard/bots", lang, false);
    const menu = page.locator(".empty-state .menu.docs");
    await menu.locator("summary").click();
    await expect(menu.locator(".panel a").first()).toHaveAttribute("href", "/guide/bot");
    await expect(menu.locator(".panel")).toBeInViewport();
    await page.keyboard.press("Escape");
    await expect(menu.locator(".panel")).toBeHidden();
    await page.locator(".empty-state button.primary.new").click();
    await expect(page).toHaveURL(/\/bots\/new$/);
  });

  test(`CLI-110 a list with items has New and Documentation in its title row, and New app opens the form (${lang})`, async ({ page }) => {
    await open(page, "/dashboard/bots", lang, true);
    await expect(page.locator(".bot-list li")).toHaveCount(1);
    await expect(page.locator("main.wide header button.primary.new")).toHaveText(w.newBot);
    await expect(page.locator("main.wide header .menu.docs")).toBeVisible();
    await expect(page.locator(".empty-state")).toHaveCount(0);

    await open(page, "/dashboard/apps", lang, true);
    await expect(page.locator("text=mysite").first()).toBeVisible();
    await expect(page.locator(".empty-state")).toHaveCount(0);
    await page.locator("main.wide header button.primary.new").click();
    await expect(page.locator("form.create #site-name")).toBeVisible();
    await expect(page.locator("text=dalan service install")).toHaveCount(0);

    await open(page, "/dashboard/keys", lang, true);
    await expect(page.locator(".list-actions button.primary.new")).toHaveText(w.newKey);
    await expect(page.locator("#new-key-name")).toBeHidden();
    await page.locator(".list-actions button.primary.new").click();
    await expect(page.locator("#new-key-name")).toBeVisible();
  });

  test(`CLI-150 With AI on My bots and My apps, and Run it on a bot's and an app's page (${lang})`, async ({ page }) => {
    const withAi = lang === "fa" ? "با هوش مصنوعی" : "With AI";
    await open(page, "/dashboard/bots", lang, false);
    await expect(page.locator(".empty-state button.ai")).toHaveText(withAi);
    await open(page, "/dashboard/bots", lang, true);
    await page.locator("main.wide header button.ai").click();
    await expect(page).toHaveURL(/\/guide\/bot\?mode=ai$/);
    await expect(page.locator(".mode-switch .mode-ai")).toHaveAttribute("aria-checked", "true");
    await open(page, "/dashboard/apps", lang, true);
    await page.locator("main.wide header button.ai").click();
    await expect(page).toHaveURL(/\/guide\/site\?mode=ai$/);
    // An app's page: Run it opens the guide with this app chosen; no prompt here.
    await open(page, "/dashboard/apps/mysite", lang, true);
    await expect(page.locator(".run-it")).toBeVisible();
    await expect(page.locator(".code.prompt")).toHaveCount(0);
    await page.locator(".run-it button.ai").click();
    await expect(page).toHaveURL(/\/guide\/site\?site=mysite&mode=ai$/);
    await expect(page.locator("ol.flow .chooser .choice[aria-checked=true]")).toContainText("mysite");
    // A bot's page: a new token goes with "Step by step" to the guide, in memory, with no Replace token there (CLI-148).
    await open(page, "/dashboard/bots/mofidbot", lang, true);
    await page.locator(".bot-head button", { hasText: lang === "fa" ? "توکن جدید" : "New token" }).click();
    await page.locator("dialog.modal.ask button[value=yes]").click();
    await expect(page.locator(".card.token")).toBeVisible();
    await page.locator(".run-it button.by-steps").click();
    await expect(page).toHaveURL(/\/guide\/bot\?bot=mofidbot$/);
    const step = page.locator("ol.flow > li.flow-step").nth(1);
    await expect(step.locator(".chooser .choice[aria-checked=true]")).toContainText("@mofidbot");
    await expect(step.locator(".pill-line")).toBeVisible();
    await expect(step.locator("button.danger")).toHaveCount(0);
    expect(await page.evaluate(() => JSON.stringify({ ...localStorage, ...sessionStorage }))).not.toContain("replacedtoken");
  });

  test(`CLI-162 Console in My apps opens the console guide with the one ready command (${lang})`, async ({ page }) => {
    await open(page, "/dashboard/apps", lang, false);
    await expect(page.locator(".empty-state button.console-open")).toHaveText(lang === "fa" ? "کنسول" : "Console");
    await open(page, "/dashboard/apps", lang, true);
    await page.locator("main.wide header button.console-open").click();
    await expect(page).toHaveURL(/\/guide\/console$/);
    const steps = page.locator("ol.flow > li.flow-step");
    await expect(steps).toHaveCount(12);
    // The suggested name comes from the server and fills the box; type only after it.
    await expect(page.locator("#console-name")).toHaveValue("shell");
    await page.locator("#console-name").fill("mypc");
    await expect(steps.nth(4).locator(".command-line code")).toHaveText("dalan console setup --name mypc");
    await expect(steps.nth(6).locator(".waiting")).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBe(true);
  });

  test(`CLI-164 the console name is a free shell word, never the user's name (${lang})`, async ({ page }) => {
    await open(page, "/guide/console", lang, true);
    const steps = page.locator("ol.flow > li.flow-step");
    // `console` is taken by another builder, so the first free one is suggested.
    await expect(page.locator("#console-name")).toHaveValue("shell");
    await expect(steps.nth(4).locator(".command-line code")).toHaveText("dalan console setup --name shell");
    await expect(page.locator(".console-have")).toHaveCount(0);
    expect(await page.locator("#console-name").inputValue()).not.toMatch(/test|pc/);
  });

  for (const state of ["on", "off"] as const) {
    test(`CLI-164 a builder who has a console is told so, with Open console when it is on: ${state} (${lang})`, async ({ page }) => {
      await page.context().addCookies([{ name: "console", value: state, url: "http://localhost:4173" }]);
      await open(page, "/guide/console", lang, true);
      const have = page.locator(".console-have");
      await expect(have).toContainText("terminal");
      await expect(page.locator("#console-name")).toHaveValue("terminal");
      await expect(page.locator("ol.flow > li.flow-step").nth(4).locator(".command-line code")).toHaveText("dalan console setup --name terminal");
      await expect(have.locator("button.primary")).toHaveCount(state === "on" ? 1 : 0);
      await expect(have.locator("a")).toHaveCount(0);
      if (state === "on") await expect(page.locator("ol.flow > li.flow-step").nth(6).locator(".waiting.ready")).toContainText("terminal", { timeout: 8000 });
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBe(true);
    });
  }

  test(`CLI-110 a bot's page has no run guide, only Documentation (${lang})`, async ({ page }) => {
    await open(page, "/dashboard/bots/mofidbot", lang, true);
    await expect(page.locator(".bot-head")).toBeVisible();
    await expect(page.locator("main.wide header .menu.docs")).toBeVisible();
    await expect(page.locator("section.guide, .os-tabs, .steps")).toHaveCount(0);
    await expect(page.getByText("claude mcp add")).toHaveCount(0);
  });
}
