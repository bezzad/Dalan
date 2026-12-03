// Rules: CLI-157, CLI-161
// In a real browser, in both languages: "My domain" on an app's page and the domain guide with its live checks.
import { expect, test, type Page } from "@playwright/test";

const origin = "http://localhost:4173";

async function open(page: Page, path: string, lang: "fa" | "en", dom: string, check = "none"): Promise<void> {
  await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
  await page.context().addCookies([
    { name: "full", value: "1", url: origin }, { name: "dom", value: dom, url: origin }, { name: "check", value: check, url: origin },
  ]);
  await page.goto(path);
}

const noSideScroll = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1);

for (const lang of ["en", "fa"] as const) {
  test(`CLI-157 a waiting domain shows its two records with Copy and the guide (${lang})`, async ({ page }) => {
    await open(page, "/dashboard/apps/mysite", lang, "waiting");
    const card = page.locator("section.domains");
    await expect(card.locator("li.domain")).toContainText("www.example.ir");
    await expect(card.locator("li.domain .line .badge.off")).toBeVisible();
    const records = card.locator(".dns-record");
    await expect(records).toHaveCount(2);
    await expect(records.nth(0).locator(".dns-head")).toContainText("CNAME");
    await expect(records.nth(0).locator(".command-line pre")).toHaveText("mysite.dalans.ir");
    await expect(records.nth(1).locator(".dns-head code")).toHaveText("_dalan.www");
    await expect(records.nth(1).locator(".command-line pre")).toHaveText("dalan-k7q2m4xw9ztn3bva5hrc6ed8yfgs2jpu");
    await card.locator("button.guide").click();
    await expect(page).toHaveURL(/\/guide\/domain\?site=mysite&domain=www\.example\.ir$/);
    expect(await noSideScroll(page)).toBe(true);
  });

  test(`CLI-157 an active domain shows Active and its link, no records; none shows the field (${lang})`, async ({ page }) => {
    await open(page, "/dashboard/apps/mysite", lang, "active");
    const card = page.locator("section.domains");
    await expect(card.locator(".badge.ok")).toBeVisible();
    await expect(card.locator("li.domain a.button.out")).toHaveAttribute("href", "https://www.example.ir");
    await expect(card.locator(".dns-record")).toHaveCount(0);
    await page.context().addCookies([{ name: "dom", value: "none", url: origin }]);
    await page.reload();
    await expect(page.locator("section.domains .empty-line")).toBeVisible();
    await expect(page.locator("section.domains #domain-host")).toBeVisible();
  });

  test(`CLI-161 the guide: five steps, the records, and each live part on its own (${lang})`, async ({ page }) => {
    await open(page, "/guide/domain?site=mysite&domain=www.example.ir", lang, "waiting", "txt");
    const steps = page.locator("ol.flow > li.flow-step");
    await expect(steps).toHaveCount(5);
    await expect(steps.nth(1).locator(".command-line pre")).toHaveText("mysite.dalans.ir");
    await expect(steps.nth(2).locator(".command-line pre")).toHaveText("dalan-k7q2m4xw9ztn3bva5hrc6ed8yfgs2jpu");
    const parts = steps.nth(4).locator(".check-parts li");
    await expect(parts).toHaveCount(3);
    await expect(parts.nth(0)).toHaveClass(/done/);
    await expect(parts.nth(1)).not.toHaveClass(/done/);
    await expect(parts.nth(1).locator(".note")).toBeVisible();
    await expect(steps.nth(4).locator("button", { hasText: /./ })).toBeVisible();
    await expect(page.locator("section.problems li")).toHaveCount(4);
    expect(await noSideScroll(page)).toBe(true);
  });

  test(`CLI-161 when all three parts pass the box turns green with the domain's link (${lang})`, async ({ page }) => {
    await open(page, "/guide/domain?site=mysite&domain=www.example.ir", lang, "waiting", "done");
    const box = page.locator(".waiting.checks.ready");
    await expect(box).toBeVisible({ timeout: 8000 });
    await expect(box.locator("a")).toHaveAttribute("href", "https://www.example.ir");
    await expect(box.locator(".ready-mark.big")).toBeVisible();
  });
}
