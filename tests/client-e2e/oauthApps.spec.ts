// Rules: CLI-190, AUTH-56, AUTH-67, CLI-184
import { expect, test, type Page } from "@playwright/test";
import { appConsent, appFixture, appId, appPath, loginFixture, logo, logoPath } from "./oauth-fixture";

const apiPath = "/api/oauth/apps";
const detail = apiPath + "/" + appId;
const rules = "/api/oauth/clients/" + appId + "/rules";
const image = { name: "logo.png", mimeType: "image/png", buffer: logo };

async function owner(page: Page, lang: "fa" | "en", width: number, theme = "light", registered = true) {
  const app = appFixture();
  const writes: { method: string; path: string; body: unknown }[] = [];
  await page.setViewportSize({ width, height: width === 740 ? 360 : 900 });
  await page.addInitScript(([language, mode]) => {
    localStorage.setItem("dalan.lang", language);
    localStorage.setItem("dalan.theme", mode);
    localStorage.setItem("dalan.consent", "required");
  }, [lang, theme]);
  await page.route("**" + logoPath + "*", route => route.fulfill({ body: logo, contentType: "image/png" }));
  await page.route("**/api/oauth/**", route => {
    const request = route.request();
    const method = request.method(), path = new URL(request.url()).pathname;
    if (method === "GET") {
      if (path === "/api/oauth/clients") return route.fulfill({ json: loginFixture() });
      if (path === apiPath) return route.fulfill({ json: { apps: registered ? [app] : [] } });
      if (path === detail && registered) return route.fulfill({ json: app });
      return route.fulfill({ status: 404, json: { error: "app_not_found" } });
    }
    const body = path.endsWith("/logo") ? request.postDataBuffer() : request.postData() ? request.postDataJSON() : null;
    writes.push({ method, path, body });
    if (method === "POST" && path === apiPath) {
      Object.assign(app, body);
      registered = true;
      return route.fulfill({ status: 201, json: app.client_type === "public" ? app : { ...app, secret: "first-example" } });
    }
    if (method === "DELETE" && path === detail) {
      registered = false;
      return route.fulfill({ status: 204 });
    }
    if (path === detail + "/logo") {
      if (method === "PUT" && (!Buffer.isBuffer(body) || !logo.equals(body))) return route.fulfill({ status: 400, json: { error: "invalid_logo" } });
      app.logo = method === "PUT" ? logoPath : null;
      return route.fulfill({ json: app });
    }
    if (path === detail + "/secret" && method === "POST" && app.client_type === "confidential")
      return route.fulfill({ json: { ...app, secret: "next-example" } });
    if (method === "PUT" && (path === detail || path === rules)) {
      Object.assign(app, body);
      return route.fulfill({ json: app });
    }
    return route.fulfill({ status: 400, json: { error: "bad_request" } });
  });
  return { app, writes };
}

async function fits(page: Page) {
  await page.evaluate(async () => { await document.fonts.ready; });
  const overflow = await page.evaluate(() => [document.documentElement, ...document.querySelectorAll(
    ".workspace, .workspace header, .workspace .scroller, .workspace .card, .app-identity, .login-app-list .line, .app-group, .app-field, .policy-preview, .oauth-connect",
  )].filter(el => el.scrollWidth > el.clientWidth + 1).map(el => el.className || el.tagName));
  expect(overflow).toEqual([]);
}

for (const lang of ["fa", "en"] as const) {
  const name = lang === "fa" ? "کلاس زبان" : "Language class";
  for (const theme of ["dark", "light"] as const) {
    test(`AUTH-77 rejected callbacks stay on Dalan with both paths (${lang}, ${theme})`, async ({ page }) => {
      await owner(page, lang, 320, theme);
      await page.route("**/oauth/authorize", route => route.request().method() !== "POST" ? route.continue() :
        route.fulfill({ status: 400, json: { error: "invalid_redirect_uri", redirect_uri: "https://shop.example/cb/",
          accepted: ["https://shop.example/cb"], site: false } }));
      await page.goto("/oauth/authorize?client_id=mysite");
      await expect(page.locator(".consent .facts dd")).toHaveText(["https://shop.example/cb/", "https://shop.example/cb"]);
      await expect(page.locator(".consent a")).toHaveCount(0);
      await fits(page);
    });
  }
  const title = lang === "fa" ? "ثبت برنامه‌ی ورود" : "New login app";
  test(`CLI-39 CLI-190 the first site appears beside an existing login app immediately (${lang})`, async ({ page }) => {
    await owner(page, lang, 375);
    const site = { id: 2, name: "shop", url: "http://shop.localhost", online: false };
    const sites: (typeof site)[] = [];
    await page.route("**/api/sites", route => {
      if (route.request().method() === "POST") {
        sites.push(site);
        return route.fulfill({ status: 201, json: site });
      }
      return route.fulfill({ json: { domain: "localhost", scheme: "http", tunnel_url: "", sites } });
    });
    await page.goto("/dashboard/apps");
    await page.locator(".workspace button.new").click();
    await page.locator("#site-name").fill(site.name);
    await page.locator("form.create button[type=submit]").click();
    await expect(page.locator(".app-list a[href='/dashboard/apps/shop']")).toBeVisible();
    await expect(page.locator(".login-app-list a")).toHaveAttribute("href", appPath);
  });

  test(`CLI-190 register, edit, change credentials and delete an independent client (${lang})`, async ({ page }) => {
    const { writes } = await owner(page, lang, 375, "dark", false);
    await page.goto("/dashboard/apps");
    await page.getByRole("button", { name: title }).click();
    const form = page.locator(".login-app-form");
    const submit = form.locator("button[type=submit]");
    await page.locator("#new-login-app-name").fill(name);
    await page.locator("#new-login-app-description").fill("Example");
    const returns = page.locator("#new-login-app-redirects");
    const logout = page.locator("#new-login-app-logouts");
    await returns.fill("http://levelwise.example/cb");
    await submit.click();
    await expect(returns).toBeFocused();
    await expect(returns).toHaveAccessibleDescription(/HTTPS.*localhost/);
    await returns.fill("https://levelwise.example/cb\nhttp://[::1]:123/cb");
    await logout.fill("https://levelwise.example/#end");
    await submit.click();
    await expect(logout).toHaveAttribute("aria-invalid", "true");
    expect(writes).toEqual([]);
    await logout.fill("https://levelwise.example/end");
    await form.locator("[value=email]").check();
    await form.locator("[type=file]").setInputFiles({ ...image, buffer: Buffer.from("invalid") });
    // Wait for the one-time secret before letting the independent logo request complete.
    let release!: () => void;
    const pending = new Promise<void>(resolve => { release = resolve; });
    await page.route("**" + detail + "/logo", async route => {
      await pending;
      await route.fallback();
    }, { times: 1 });
    await submit.click();
    try {
      await expect(form.locator(".code pre")).toHaveText("first-example");
      await expect(form.locator("button.copy")).toBeEnabled();
    } finally {
      release();
    }
    await expect(form.locator("[role=alert]")).toContainText("PNG");
    await expect(form.locator(".code pre")).toHaveText("first-example");
    expect(writes[0]).toEqual({ method: "POST", path: apiPath, body: {
      name, description: "Example", client_type: "confidential", scopes: ["openid", "profile", "email"],
      redirect_uris: ["https://levelwise.example/cb", "http://[::1]:123/cb"], post_logout_redirect_uris: ["https://levelwise.example/end"],
    } });
    await form.locator("a.primary").click();
    await expect(page).toHaveURL(appPath);
    await expect(page.locator(".app-head")).toContainText(name);
    // The rules now have a sample policy. The one-time secret is gone.
    await expect(page.locator(".code pre")).toHaveCount(0);
    await expect(page.locator("body")).not.toContainText("first-example");
    const fields = page.locator(".app-details");
    await expect(fields.getByRole("radio")).toHaveCount(0);
    await fields.locator('input[type=text]').fill("Edited");
    await page.locator(".app-head input[type=file]").setInputFiles(image);
    await expect(page.locator(".app-head img")).toHaveAttribute("src", new RegExp("^" + logoPath));
    expect(writes.at(-1)).toEqual({ method: "PUT", path: detail + "/logo", body: logo });
    await page.locator(".app-head button.danger").click();
    await page.locator("dialog [value=yes]").click();
    await expect(page.locator(".app-head img")).toHaveCount(0);
    const email = page.locator('[value="VERIFIED_EMAIL"]');
    await email.check();
    await fields.locator("[value=email]").uncheck();
    await fields.locator("[value=phone]").check();
    await fields.locator("[value=offline_access]").check();
    await expect(page.locator(".claim-list")).not.toContainText("email_verified");
    await expect(page.locator(".claim-list")).not.toContainText("phone_number");
    await page.locator(".oauth-rules label.check input").check();
    await expect(page.locator(".claim-list")).toContainText("phone_number");
    await fields.locator('textarea[id$="-redirects"]').fill("https://updated.example/login");
    await fields.locator("button[type=submit]").click();
    await expect(page.locator(".app-head")).toContainText("Edited");
    await expect(page.locator(".oauth-connect")).toContainText("https://updated.example");
    expect(writes.at(-1)).toEqual({ method: "PUT", path: detail, body: {
      name: "Edited", description: "Example", redirect_uris: ["https://updated.example/login"],
      post_logout_redirect_uris: ["https://levelwise.example/end"], scopes: ["openid", "profile", "phone", "offline_access"],
    } });
    await page.locator(".rotate-secret").click();
    await page.locator("dialog [value=no]").click();
    expect(writes.some(w => w.path.endsWith("/secret"))).toBe(false);
    await page.locator(".rotate-secret").click();
    await page.locator("dialog [value=yes]").click();
    await expect(page.locator(".app-secret pre")).toHaveText("next-example");
    await expect(email).toBeChecked();
    await page.locator(".oauth-rules button[type=submit]").click();
    await expect(page.locator(".oauth-rules button[type=submit]")).not.toHaveClass(/primary/);
    expect(writes.at(-1)).toEqual({ method: "PUT", path: rules, body: {
      account_policy: "VERIFIED_EMAIL", method_policy: "ANY_SUPPORTED_METHOD", max_auth_age: null, phone_allowed: true,
      id_token_alg: "RS256",
    } });
    await page.reload();
    await expect(email).toBeChecked();
    await expect(page.locator("body")).not.toContainText("next-example");
    await page.locator(".card.danger button").click();
    await page.locator("dialog [value=no]").click();
    expect(writes.at(-1)?.path).toBe(rules);
    await page.locator(".card.danger button").click();
    await page.locator("dialog [value=yes]").click();
    await expect(page.locator(".empty-state")).toBeVisible();
    expect(writes.at(-1)).toMatchObject({ method: "DELETE", path: detail });
  });

  test(`CLI-190 server errors stay beside the affected field without discarding edits (${lang})`, async ({ page }) => {
    const { writes } = await owner(page, lang, 320, "dark");
    await page.goto(appPath);
    const form = page.locator(".app-details");
    const logout = form.locator('textarea[id$="-logouts"]');
    const submit = form.locator("button[type=submit]");
    const edited = form.locator("input[type=text]");
    await edited.fill(name);
    await logout.fill("https://levelwise.example/exit");
    await page.route("**" + detail, route => route.fulfill({
      status: 400, json: { error: "invalid_post_logout_redirect_uri" },
    }), { times: 1 });
    await submit.click();
    await expect(logout).toBeFocused();
    await expect(logout).toHaveAttribute("aria-invalid", "true");
    await expect(form.getByRole("alert")).toContainText("HTTPS");
    await expect(edited).toHaveValue(name);
    await logout.fill("https://levelwise.example/end");
    await expect(form.getByRole("alert")).toHaveCount(0);
    await expect(logout).not.toHaveAttribute("aria-invalid", "true");
    await submit.click();
    await expect(page.locator(".app-head")).toContainText(name);
    expect(writes.at(-1)?.body).toMatchObject({ name, post_logout_redirect_uris: ["https://levelwise.example/end"] });
  });

  test(`CLI-190 public clients have no secret and only show their own scopes (${lang})`, async ({ page }) => {
    const { writes } = await owner(page, lang, 320, "light", false);
    await page.goto("/dashboard/apps");
    await page.locator(".login-app-new").click();
    await page.locator("[value=public]").check();
    await page.locator("#new-login-app-name").fill(name);
    await page.locator("#new-login-app-redirects").fill("http://localhost/cb");
    await page.locator("[value=profile]").uncheck();
    await page.locator(".login-app-form button[type=submit]").click();
    await expect(page.locator(".login-app-form")).toContainText("PKCE");
    expect(writes[0]?.body).toMatchObject({ client_type: "public", scopes: ["openid"] });
    await page.locator(".login-app-list a").click();
    await expect(page.locator(".oauth-scopes")).toHaveText("openid");
    await expect(page.locator(".claim-list")).not.toContainText("preferred_username");
    await expect(page.locator(".oauth-connect")).toContainText("code_verifier");
    await expect(page.locator(".rotate-secret, .app-security .code, .code pre")).toHaveCount(0);
  });

  test(`CLI-190 a missing app offers a way back and no credential actions (${lang})`, async ({ page }) => {
    const { writes } = await owner(page, lang, 320, "dark", false);
    await page.goto(appPath);
    const back = page.locator(".workspace a.primary");
    await expect(back).toHaveAttribute("href", "/dashboard/apps");
    await expect(page.locator(".app-details, .rotate-secret, .oauth-rules, .card.danger")).toHaveCount(0);
    await back.click();
    await expect(page.locator(".empty-state")).toBeVisible();
    expect(writes).toEqual([]);
  });

  test(`CLI-190 connection details stay available when rules cannot load (${lang})`, async ({ page }) => {
    await owner(page, lang, 320, "dark");
    await page.route("**/api/oauth/clients", route => route.fulfill({ status: 503, json: { error: "unavailable" } }));
    await page.goto(appPath);
    await expect(page.locator(".app-rules [role=alert]")).toBeVisible();
    await expect(page.locator(".oauth-rules")).toHaveCount(0);
    await expect(page.locator(".oauth-connect")).toContainText("https://levelwise.example");
    await expect(page.locator(".oauth-connect")).toContainText("/oauth/token");
    await fits(page);
  });

  test(`AUTH-56 the consent page shows an app's identity and its actual return host (${lang})`, async ({ page }) => {
    await owner(page, lang, 320);
    await appConsent(page, name);
    await page.goto("/oauth/authorize");
    await expect(page.locator(".consent h1")).toContainText("levelwise.example");
    await expect(page.locator(".app-identity")).toContainText(name);
    await expect(page.locator(".app-identity")).toContainText(appFixture().description);
    await expect(page.locator(".app-identity img")).toHaveAttribute("src", logoPath);
    await fits(page);
  });

  for (const theme of ["light", "dark"]) for (const width of [320, 375, 740, 1280]) {
    test(`CLI-184 CLI-190 app list, registration and details fit (${lang}, ${theme}, ${width})`, async ({ page }) => {
      const { app } = await owner(page, lang, width, theme);
      app.name = "LongName".repeat(7);
      app.description = "LongDescription".repeat(17);
      await page.goto("/dashboard/apps");
      await expect(page.locator("html")).toHaveAttribute("dir", lang === "fa" ? "rtl" : "ltr");
      await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
      const row = page.locator(".login-app-list a");
      await expect(row).toHaveAttribute("href", appPath);
      await fits(page);
      await page.getByRole("button", { name: title }).click();
      await expect(page.locator(".login-app-form [value=openid]")).toBeDisabled();
      await expect(page.getByRole("radio", { name: /.+/ })).toHaveCount(2);
      await fits(page);
      await row.click();
      await expect(page.locator(".oauth-rules")).toBeVisible();
      await expect(page.locator(".app-details textarea[dir=ltr]")).toHaveCount(2);
      await expect(page.locator(".app-head dd[dir=ltr]").first()).toHaveText(appId);
      await fits(page);
    });
  }
}
