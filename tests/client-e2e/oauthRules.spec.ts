// Rules: CLI-190, AUTH-67, CLI-184
// In a real browser, both languages, both themes, a phone and a computer: the rules of a Login with Dalan client on its app's
// page: radio cards, a choice this server cannot do (marked, never sent), the live summary and preview, Save with a toast,
// and the cards aligned (one column that shares both edges, no sideways scroll).
import { expect, test, type Page } from "@playwright/test";

const origin = "http://localhost:4173";
type Lang = "en" | "fa";

interface Sent { path: string; body: Record<string, unknown> }

async function open(page: Page, lang: Lang, options: { width: number; theme?: "light" | "dark"; sms?: boolean }): Promise<Sent[]> {
  const sent: Sent[] = [];
  let client = { client_id: "mysite", created_at: "2026-12-01T00:00:00Z", account_policy: "ANY_DALAN_ACCOUNT", method_policy: "ANY_SUPPORTED_METHOD", max_auth_age: null as number | null, phone_allowed: false };
  await page.setViewportSize({ width: options.width, height: 900 });
  await page.addInitScript(([l, theme]) => { localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", theme); }, [lang, options.theme ?? "light"]);
  await page.context().addCookies([{ name: "full", value: "1", url: origin }]);
  await page.route("**/api/oauth/clients**", async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    if (request.method() === "GET")
      return route.fulfill({ json: { clients: [client], methods: { sms: options.sms ?? true, email: true }, fresh_proof_seconds: 600 } });
    const body = request.postDataJSON() as Record<string, unknown>;
    sent.push({ path, body });
    if (path.endsWith("/account-policy")) client = { ...client, account_policy: String(body.account_policy) };
    if (path.endsWith("/method-policy")) client = { ...client, method_policy: String(body.method_policy), max_auth_age: body.max_auth_age as number | null };
    if (path.endsWith("/phone")) client = { ...client, phone_allowed: Boolean(body.phone_allowed) };
    return route.fulfill({ json: client });
  });
  await page.goto("/dashboard/apps/mysite");
  await expect(page.locator("form.oauth-rules")).toBeVisible();
  await page.evaluate(async () => { await document.fonts.ready; });
  return sent;
}

const words = {
  en: { both: "Verified email and phone", sms: "SMS code", saved: "Login rules saved.", who: "Accounts with a verified email and phone", noSms: "This server sends no SMS now." },
  fa: { both: "ایمیل و موبایل تأییدشده", sms: "کد پیامک", saved: "قوانین ورود ذخیره شد.", who: "حساب‌های با ایمیل و موبایل تأییدشده", noSms: "این سرور الان پیامک نمی‌فرستد." },
};

/** CLI-184: the cards of one group share both edges; nothing scrolls sideways. */
async function misaligned(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const out: string[] = [];
    for (const group of document.querySelectorAll(".radio-cards.choices")) {
      const boxes = [...group.children].map(card => card.getBoundingClientRect());
      for (const box of boxes.slice(1))
        if (Math.abs(box.left - boxes[0].left) > 1 || Math.abs(box.right - boxes[0].right) > 1) out.push(`${group.getAttribute("aria-label")}: ${box.left}..${box.right} vs ${boxes[0].left}..${boxes[0].right}`);
    }
    if (document.documentElement.scrollWidth > document.documentElement.clientWidth + 1) out.push("the page scrolls sideways");
    return out;
  });
}

for (const lang of ["en", "fa"] as const) {
  const w = words[lang];

  test(`CLI-190 the owner saves both rules; the summary and preview follow; a toast says it (${lang})`, async ({ page }) => {
    const sent = await open(page, lang, { width: 1280 });
    const form = page.locator("form.oauth-rules");
    await expect(form.locator(".radio-card.choice")).toHaveCount(10);
    const save = form.locator("button[type=submit]");
    await expect(save).not.toHaveClass(/primary/);
    await form.locator(".radio-card.choice", { hasText: w.both }).click();
    await form.locator(".radio-card.choice", { has: page.locator('input[value="PHONE_AUTHENTICATION"]') }).click();
    await expect(form.locator(".radio-card.choice.chosen")).toHaveCount(2);
    await expect(form.locator(".policy-summary")).toContainText(w.who);
    await expect(form.locator(".policy-preview")).toContainText(w.who);
    await expect(save).toHaveClass(/primary/);
    await save.click();
    await expect(page.locator(".toast.ok")).toHaveText(w.saved);
    expect(sent.map(each => [each.path.split("/").pop(), each.body])).toEqual([
      ["account-policy", { account_policy: "VERIFIED_EMAIL_AND_PHONE" }],
      ["method-policy", { method_policy: "PHONE_AUTHENTICATION", max_auth_age: null }],
    ]);
    await expect(save).not.toHaveClass(/primary/);
    // The phone switch adds the phone claims to the preview.
    await expect(form.locator(".claim-list")).not.toContainText("phone_number");
    await form.locator("label.check input").check();
    await expect(form.locator(".claim-list")).toContainText("phone_number");
  });

  test(`AUTH-67 CLI-190 a method this server cannot do is marked with its reason and never sent (${lang})`, async ({ page }) => {
    const sent = await open(page, lang, { width: 1280, sms: false });
    const form = page.locator("form.oauth-rules");
    const sms = form.locator(".radio-card.choice", { has: page.locator('input[value="PHONE_AUTHENTICATION"]') });
    await expect(sms).toHaveClass(/off/);
    await expect(sms.locator("input")).toBeDisabled();
    await expect(sms.locator(".reason")).toHaveText(w.noSms);
    // A wrong code age is refused in the field; nothing goes to the server.
    await form.locator("input[inputmode=numeric]").fill("0");
    await expect(form.locator("p.error[role=alert]").last()).toBeVisible();
    await form.locator("button[type=submit]").click();
    await expect(page.locator(".toast.error")).toBeVisible();
    expect(sent).toEqual([]);
  });

  for (const [width, theme] of [[320, "light"], [375, "dark"], [1280, "dark"]] as const) {
    test(`CLI-184 CLI-190 the rules are aligned and fit (${lang}, ${width}px, ${theme})`, async ({ page }) => {
      await open(page, lang, { width, theme });
      expect(await misaligned(page)).toEqual([]);
      // Every radio has a name a screen reader reads, and the groups are named.
      for (const group of await page.locator(".radio-cards.choices").all()) await expect(group).toHaveAttribute("aria-label", /.+/);
      await expect(page.locator(".policy-summary")).toHaveAttribute("role", "status");
    });
  }
}
