// Rules: CLI-190, AUTH-67, CLI-184
// In a real browser, both languages, both themes, a phone and a computer: the rules of a Login with Dalan client on its app's
// page: radio cards, a choice this server cannot do (marked, never sent), the live summary and preview, Save with a toast,
// and the cards aligned (one column that shares both edges, no sideways scroll).
import { expect, test, type Page } from "@playwright/test";
import { loginFixture } from "./oauth-fixture";

const origin = "http://localhost:4173";
type Lang = "en" | "fa";

interface Sent { path: string; body: Record<string, unknown> }

async function open(page: Page, lang: Lang, options: {
  width: number; theme?: "light" | "dark"; sms?: boolean; off?: boolean; age?: number; method?: string; failSave?: boolean;
}): Promise<Sent[]> {
  const sent: Sent[] = [];
  const fixture = loginFixture();
  const client = fixture.clients[0]!;
  let enabled = !options.off;
  fixture.methods.sms = options.sms ?? true;
  client.max_auth_age = options.age ?? null;
  client.method_policy = options.method ?? client.method_policy;
  await page.setViewportSize({ width: options.width, height: options.width === 740 ? 360 : 900 });
  await page.addInitScript(([l, theme]) => { localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", theme); }, [lang, options.theme ?? "light"]);
  await page.context().addCookies([{ name: "full", value: "1", url: origin }]);
  await page.route("**/api/oauth/clients**", async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    if (request.method() === "GET")
      return route.fulfill({ json: { ...fixture, clients: enabled ? [client] : [] } });
    const body = (request.postDataJSON() ?? {}) as Record<string, unknown>;
    sent.push({ path, body });
    if (request.method() === "DELETE") {
      enabled = false;
      return route.fulfill({ status: 204 });
    }
    if (request.method() === "POST") {
      enabled = true;
      return route.fulfill({ json: { ...client, secret: path.endsWith("/secret") ? "second-sample" : "first-sample" } });
    }
    if (options.failSave) return route.fulfill({ status: 400, json: { error: "method_unavailable" } });
    Object.assign(client, body);
    return route.fulfill({ json: client });
  });
  await page.goto("/dashboard/apps/mysite");
  await expect(page.locator("#oidc-1")).toBeVisible();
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
    for (const element of document.querySelectorAll(".login-site, .oauth-rules, .policy-preview, .oauth-connect, .radio-card.choice, .scroller"))
      if (element.scrollWidth > element.clientWidth + 1) out.push(`${element.className} scrolls sideways`);
    if (document.documentElement.scrollWidth > document.documentElement.clientWidth + 1) out.push("the page scrolls sideways");
    return out;
  });
}

for (const lang of ["en", "fa"] as const) {
  const w = words[lang];

  for (const theme of ["light", "dark"] as const) {
    test(`AUTH-76 CLI-193 test login and recent results use saved rules (${lang}, ${theme})`, async ({ page }) => {
      await open(page, lang, { width: 320, theme });
      await page.route("**/api/oauth/clients/mysite/sign-ins", route => route.fulfill({ json: { sign_ins: [{
        at: "2026-12-01T12:00:00Z", step: "token", result: "invalid_client", redirect_uri: "https://shop.example/cb",
        scopes: "openid profile", asked: "prompt=consent",
      }] } }));
      await page.route("**/api/oauth/clients/mysite/test*", route => route.fulfill({ json: {
        result: "ok", alg: "RS256", claims: { sub: "example-sub", aud: "mysite" },
      } }));
      await page.locator(".recommend button").click();
      await expect(page.locator('[value="VERIFIED_EMAIL"]')).toBeChecked();
      await expect(page.locator(".policy-preview pre")).toContainText("VERIFIED_EMAIL");
      await page.locator(".test-login").click();
      await page.locator('dialog button[value="yes"]').click();
      const debug = page.locator(".oauth-debug");
      await expect(debug.locator("pre")).toContainText("example-sub");
      await debug.locator(".recent-logins").click();
      await expect(debug.locator("tbody")).toContainText("invalid_client");
      await expect(debug.locator("tbody")).toContainText("prompt=consent");
      expect(await misaligned(page)).toEqual([]);
    });
  }

  test(`CLI-190 the owner saves both rules; the summary and preview follow; a toast says it (${lang})`, async ({ page }) => {
    const sent = await open(page, lang, { width: 1280 });
    const form = page.locator("form.oauth-rules");
    await expect(form.locator(".radio-card.choice")).toHaveCount(12);
    const save = form.locator("button[type=submit]");
    await expect(save).not.toHaveClass(/primary/);
    await form.locator(".radio-card.choice", { hasText: w.both }).click();
    await form.locator(".radio-card.choice", { has: page.locator('input[value="PHONE_AUTHENTICATION"]') }).click();
    // The account, the authentication and (AUTH-73) the ID token algorithm.
    await expect(form.locator(".radio-card.choice.chosen")).toHaveCount(3);
    await expect(form.locator(".policy-summary")).toContainText(w.who);
    await expect(form.locator(".policy-preview")).toContainText(w.who);
    await expect(save).toHaveClass(/primary/);
    await save.click();
    await expect(page.locator(".toast.ok")).toHaveText(w.saved);
    expect(sent.map(each => [each.path.split("/").pop(), each.body])).toEqual([
      ["rules", { account_policy: "VERIFIED_EMAIL_AND_PHONE", method_policy: "PHONE_AUTHENTICATION", max_auth_age: null, phone_allowed: false, id_token_alg: "RS256" }],
    ]);
    await expect(save).not.toHaveClass(/primary/);
    // The phone switch adds the phone claims to the preview.
    await expect(form.locator(".claim-list")).not.toContainText("phone_number");
    await expect(form.locator(".oauth-scopes")).not.toContainText("phone");
    await form.locator("label.check input").check();
    await expect(form.locator(".claim-list")).toContainText("phone_number");
    await expect(form.locator(".oauth-scopes")).toContainText("phone");
    await expect(page.locator(".oauth-connect")).toContainText("https://shop.example");
    await form.locator("input[inputmode=numeric]").fill("۱۲");
    await save.click();
    await expect(save).not.toHaveClass(/primary/);
    expect(sent[1]?.body).toMatchObject({ max_auth_age: 720, phone_allowed: true });
  });

  test(`CLI-190 creating, rotating and turning off a client requires the owner's choices (${lang})`, async ({ page }) => {
    const sent = await open(page, lang, { width: 375, off: true });
    const oidc = page.locator("#oidc-1");
    const secret = page.locator(".login-site .code pre");
    await oidc.click();
    await expect(secret).toHaveText("first-sample");
    const email = page.locator('input[value="VERIFIED_EMAIL"]');
    await email.check();
    await page.locator(".rotate-secret").click();
    await page.locator('dialog button[value="no"]').click();
    await expect(secret).toHaveText("first-sample");
    await page.locator(".rotate-secret").click();
    await page.locator('dialog button[value="yes"]').click();
    await expect(secret).toHaveText("second-sample");
    await expect(email).toBeChecked();
    await page.reload();
    await expect(oidc).toBeChecked();
    await expect(secret).toHaveCount(0);
    await oidc.click();
    await page.locator('dialog button[value="no"]').click();
    await expect(oidc).toBeChecked();
    await oidc.click();
    await page.locator('dialog button[value="yes"]').click();
    await expect(page.locator("form.oauth-rules")).toHaveCount(0);
    expect(sent.map(call => call.path)).toEqual(["/api/oauth/clients", "/api/oauth/clients/mysite/secret", "/api/oauth/clients/mysite"]);
  });

  test(`AUTH-67 CLI-190 an unavailable saved method cannot be reselected, and a server refusal keeps the draft (${lang})`, async ({ page }) => {
    const sent = await open(page, lang, { width: 375, sms: false, method: "PHONE_AUTHENTICATION", age: 75, failSave: true });
    const form = page.locator("form.oauth-rules");
    const phone = form.locator('[value="PHONE_AUTHENTICATION"]');
    await expect(phone).toBeChecked();
    await expect(phone).toBeDisabled();
    await form.locator('[value="EMAIL_AUTHENTICATION"]').check();
    await expect(phone).toBeDisabled();
    await form.locator("button[type=submit]").click();
    await expect(page.locator(".toast.error")).toBeVisible();
    await expect(form.locator('[value="EMAIL_AUTHENTICATION"]')).toBeChecked();
    await expect(form.locator("button[type=submit]")).toHaveClass(/primary/);
    expect(sent[0]?.body.max_auth_age).toBe(75);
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

  test(`AUTH-67 CLI-190 an unknown saved policy is never displayed as a weaker rule (${lang})`, async ({ page }) => {
    const sent = await open(page, lang, { width: 320, method: "UNKNOWN" });
    await expect(page.locator(".login-site [role=alert]")).toBeVisible();
    await expect(page.locator(".oauth-rules")).toHaveCount(0);
    expect(sent).toEqual([]);
  });

  test(`CLI-190 login settings fail closed on a failed list or a site outside My apps (${lang})`, async ({ page }) => {
    await open(page, lang, { width: 375 });
    await page.route("**/api/oauth/clients", route => route.fulfill({ status: 503, json: { error: "unavailable" } }));
    await page.reload();
    await expect(page.locator(".card.column > p.error[role=alert]")).toBeVisible();
    await expect(page.locator("#oidc-1")).toHaveCount(0);
    await page.goto("/dashboard/apps/notmine");
    await expect(page.locator(".scroller > .card button.primary")).toBeVisible();
    await expect(page.locator(".login-site")).toHaveCount(0);
  });

  test(`CLI-190 a keyboard user can change rules and return to the invalid field (${lang})`, async ({ page }) => {
    await open(page, lang, { width: 1280 });
    await page.locator('[value="ANY_DALAN_ACCOUNT"]').press("ArrowDown");
    const email = page.locator('[value="VERIFIED_EMAIL"]');
    await expect(email).toBeChecked();
    await expect(email).toBeFocused();
    const age = page.locator("#max-age-mysite");
    await age.fill("-1");
    await age.press("Enter");
    await expect(age).toBeFocused();
    await expect(age).toHaveAttribute("aria-invalid", "true");
    await expect(age).toHaveAccessibleDescription(/.+/);
  });

  for (const theme of ["light", "dark"] as const) for (const width of [320, 375, 740, 1280]) {
    test(`CLI-184 CLI-190 the rules are aligned and fit (${lang}, ${width}px, ${theme})`, async ({ page }) => {
      await open(page, lang, { width, theme });
      await expect(page.locator("html")).toHaveAttribute("dir", lang === "fa" ? "rtl" : "ltr");
      await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
      await expect(page.getByRole("radio", { name: /.+/ })).toHaveCount(12);
      expect(await misaligned(page)).toEqual([]);
      // Every radio has a name a screen reader reads, and the groups are named.
      for (const group of await page.locator(".radio-cards.choices").all()) await expect(group).toHaveAttribute("aria-label", /.+/);
      await expect(page.locator(".policy-summary")).toHaveAttribute("role", "status");
    });
  }
}
