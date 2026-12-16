// Rules: CON-301, CON-239, CON-240, CON-241, CON-242, CON-243
// m235 sections J and K: AI accounts (one grid of Claude, Codex and This PC cards, a grey tag and Add AI account, the add form a
// card under the grid, a footer note on quotas) and the Models rows (icon, readable name, one line, round check), both languages.
import { expect, test, type Page } from "@playwright/test";

async function accounts(page: Page, lang: "en" | "fa", theme: "light" | "dark") {
  await page.addInitScript(([l, th]) => { localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", th); }, [lang, theme]);
  await page.route("**/console/api/state", async route => {
    const body = await (await route.fetch()).json();
    body.accounts = [{ name: "pc", label: "pc", added: "", note: "" }, { name: "work", label: "Work", added: "2026-12-01", note: "main account" }];
    body.default_account = "work";
    body.models = { ...body.models, codex_installed: true };
    body.codex_accounts = [{ name: "pc", label: "pc", added: "", note: "", ready: true }, { name: "side", label: "Side", added: "2026-12-04", note: "", ready: true }];
    body.default_codex_account = "pc";
    await route.fulfill({ json: body });
  });
  await page.goto("/console/#settings/accounts");
  await expect(page.locator("#card-accounts .acct-card")).toHaveCount(4);
}

for (const [lang, theme] of [["en", "light"], ["fa", "dark"]] as const) {
  test(`CON-239 Claude, Codex and This PC are cards of one grid, with their provider, note, reset and default (${lang}, ${theme})`, async ({ page }) => {
    await accounts(page, lang, theme);
    const grid = page.locator("#card-accounts .acct-grid");
    await expect(grid.locator(".acct-card")).toHaveCount(4);
    await expect(page.locator('#set-home .set-row[data-page="codex"]')).toHaveCount(0);  // no "Codex accounts ›" row
    await page.evaluate(() => { S.usage = [{ name: "work", five_hour: { used: 30, resets_at: new Date(Date.now() + 2 * 3600e3).toISOString() }, seven_day: { used: 60, resets_at: new Date(Date.now() + 3 * 86400e3).toISOString() } }]; renderAccounts(); });
    const work = grid.locator('.acct-card[data-provider="claude"][data-account="work"]');
    await expect(work.locator(".acct-mark svg")).toHaveCount(1);  // the provider's icon
    await expect(work.locator(".acct-name small")).toHaveText("Claude · work");
    await expect(work.locator(".acct-note")).toContainText("main account");
    await expect(work.locator(".acct-meters .meter")).toHaveCount(2);
    await expect(work.locator(".acct-meters")).toContainText(lang === "en" ? "Resets in" : "شروع دوباره تا");
    await expect(work.locator(".badge")).toHaveText(lang === "en" ? "Claude default" : "پیش‌فرض Claude");
    await expect(work.locator("button.edit-account")).toHaveCount(1);
    const side = grid.locator('.acct-card[data-provider="codex"][data-account="side"]');
    await expect(side.locator(".acct-name small")).toHaveText("Codex · side");
    // CON-301: a Codex card shows what is left of its own quota, with "left" in words; no data is not 0
    await page.evaluate(() => { S.codexUsage = [{ name: "side", five_hour: { used: 4, resets_at: new Date(Date.now() + 3600e3).toISOString() }, seven_day: { used: 100, resets_at: new Date(Date.now() + 86400e3).toISOString() } }, { name: "pc", error: "unsupported" }]; renderAccounts(); });
    await expect(side.locator(".acct-meters .meter")).toHaveCount(2);
    await expect(side.locator(".acct-meters .meter b").first()).toHaveText(lang === "en" ? "96% left" : "۹۶٪ مانده");
    await expect(side.locator(".acct-meters .meter").first()).toHaveClass(/\bok\b/);
    await expect(side.locator(".acct-meters .meter").nth(1)).toHaveClass(/\bbad\b/);
    await expect(side.locator('.acct-meters .meter [role="meter"]').nth(1)).toHaveAttribute("aria-valuenow", "0");
    await expect(side.locator(".acct-limit")).toBeVisible();
    await expect(work.locator(".acct-meters .meter b").first()).toHaveText(lang === "en" ? "30% used" : "۳۰٪ مصرف‌شده");  // Claude: used
    const pcCodex = grid.locator('.acct-card[data-provider="codex"][data-account="pc"]');
    await expect(pcCodex.locator(".meter")).toHaveCount(0);
    await expect(pcCodex.locator(".usage-why")).toBeVisible();
    await expect(side.locator("button.edit-account")).toHaveCount(1);
    await expect(grid.locator('.acct-card[data-account="pc"] button.edit-account')).toHaveCount(0);  // This PC: no Edit or Remove
    // one default per provider
    await expect(grid.locator('.acct-card.on[data-provider="claude"]')).toHaveCount(1);
    await expect(grid.locator('.acct-card.on[data-provider="codex"]')).toHaveCount(1);
    await expect(grid.locator(".badge")).toHaveCount(2);
    // a tap anywhere on the pick makes the card the default of its provider
    await page.route("**/console/api/settings", (route) => route.fulfill({ json: { default_codex_account: "side" } }));
    await side.locator(".acct-pick").click();
    await expect(side).toHaveClass(/\bon\b/);
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  });

  test(`CON-240 the head is a grey tag and Add AI account, no refresh and no long text (${lang}, ${theme})`, async ({ page }) => {
    await accounts(page, lang, theme);
    const head = page.locator("#card-accounts .acct-toolbar");
    await expect(head.locator(".tag-grey")).toHaveText(lang === "en" ? "Defaults for new conversations" : "پیش‌فرض برای گفت‌وگوهای جدید");
    await expect(head.locator("button")).toHaveCount(1);
    await expect(head.locator("button")).toContainText(lang === "en" ? "Add AI account" : "افزودن حساب هوش مصنوعی");
    const tag = await head.locator(".tag-grey").evaluate((e) => { const c = getComputedStyle(e); return { bg: c.backgroundColor, color: c.color, border: c.borderTopWidth }; });
    expect(tag.border).toBe("1px");
    expect(tag.bg).not.toBe("rgba(0, 0, 0, 0)");
    expect(await page.locator("#card-accounts").innerText()).not.toMatch(/New sessions start on the default account|سشن‌های جدید با اکانت پیش‌فرض/);
    // tag and button on one centre line
    const dy = await head.evaluate((h) => { const a = h.querySelector(".tag-grey")!.getBoundingClientRect(), b = h.querySelector("button")!.getBoundingClientRect(); return Math.abs(a.y + a.height / 2 - (b.y + b.height / 2)); });
    expect(dy).toBeLessThanOrEqual(1);
  });

  test(`CON-241 Add AI account is a card under the grid in two columns (${lang}, ${theme})`, async ({ page }) => {
    await accounts(page, lang, theme);
    await page.locator("#card-accounts .add-account").click();
    const form = page.locator("#card-accounts form.add-form:not(.edit-form)");
    await expect(form).toBeVisible();
    const m = await page.evaluate(() => {
      const r = (s: string) => document.querySelector(s)!.getBoundingClientRect();
      const g = r("#card-accounts .acct-grid"), f = r("#card-accounts form.add-form:not(.edit-form)");
      const n = r('#card-accounts form.add-form [name="name"]'), l = r('#card-accounts form.add-form [name="label"]');
      return { under: f.top >= g.bottom - 1, same: Math.abs(n.y - l.y) <= 1, apart: Math.abs(n.x - l.x) > 100 };
    });
    expect(m.under).toBe(true);
    expect(m.same).toBe(true);  // name and display name side by side
    expect(m.apart).toBe(true);
    await expect(form.locator('[name="token"]')).toBeVisible();  // Claude: its token
    await form.locator('select[name="provider"]').selectOption("codex");
    await expect(form.locator('[name="token"]')).toBeHidden();
    await expect(form.locator('select[name="way"]')).toBeVisible();
    await expect(page.locator("#card-accounts .set-foot-note")).toBeVisible();
  });

  test(`CON-242 a footer note explains the quotas, after the grid (${lang}, ${theme})`, async ({ page }) => {
    await accounts(page, lang, theme);
    const note = page.locator("#card-accounts .set-foot-note");
    await expect(note).toContainText(lang === "en" ? "5-hour and weekly" : "پنج‌ساعته و هفتگی");
    const after = await page.evaluate(() => document.querySelector("#card-accounts .acct-grid")!.getBoundingClientRect().bottom <= document.querySelector("#card-accounts .set-foot-note")!.getBoundingClientRect().top + 1);
    expect(after).toBe(true);
  });

  test(`CON-243 model rows have an icon, a readable name, one line and a round check (${lang}, ${theme})`, async ({ page }) => {
    await page.addInitScript(([l, th]) => { localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", th); }, [lang, theme]);
    await page.route("**/console/api/state", async route => {
      const body = await (await route.fetch()).json();
      body.models = { ...body.models, claude: ["default", "sonnet", "claude-opus-5-5"], all: undefined };
      await route.fulfill({ json: body });
    });
    await page.goto("/console/#settings/models");
    const rows = page.locator('#card-models [data-part="parent"] .model-option');
    await expect(rows).toHaveCount(3);  // the three Claude models (Codex is not installed)
    const names = await rows.evaluateAll((els) => els.map((e) => e.querySelector(".model-text b")!.textContent));
    expect(names.slice(0, 3)).toEqual([lang === "en" ? "Default model" : "مدل پیش‌فرض", "Sonnet", "Opus 5.5"]);
    for (const r of await rows.all()) {
      await expect(r.locator(".model-symbol svg")).toHaveCount(1);
      await expect(r.locator(".model-check svg")).toHaveCount(1);
      await expect(r.locator(".model-text small")).not.toBeEmpty();
      const one = await r.locator(".model-text small").evaluate((e) => { const c = getComputedStyle(e); return c.whiteSpace === "nowrap"; });
      expect(one).toBe(true);
    }
    const text = await rows.first().innerText();
    expect(text).not.toMatch(/Default\s+default/i);
    expect(await page.locator('#card-models [data-part="parent"]').innerText()).not.toContain("claude-opus-5-5");
  });
}
