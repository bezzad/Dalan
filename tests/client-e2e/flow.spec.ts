// Rules: CLI-111, CLI-135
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
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("mysite", { timeout: 8000 });
    await expect(steps.nth(2).locator(".waiting .spinner")).toHaveCount(0);
    const row = steps.nth(4).locator(".traffic tbody tr").first();
    await expect(row).toContainText("/hello", { timeout: 8000 });
    await expect(row).toContainText("5.6.7.8");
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
    await expect(steps.nth(2).locator(".waiting.ready")).toContainText("@mofidbot", { timeout: 8000 });
    await expect(steps.nth(3).locator(".command-line pre")).toHaveText("http://localhost:4173/@mofidbot");
  });
}
