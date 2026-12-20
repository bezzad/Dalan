// Rules: AUTH-60, AUTH-69
// In a real browser: Dalan's authorize page asks only for the missing step, names the app and the reason, then posts the same
// authorize request again by itself (A, C, D). Cancel goes back to the app with access_denied and the same state (E).
// prompt=none never draws a screen, even with no session (F). The server is played with page.route.
import { expect, test, type Page, type Route } from "@playwright/test";

const query = "response_type=code&client_id=shop&redirect_uri=http%3A%2F%2Flocalhost%3A4173%2Fcb&scope=openid&state=st-1&code_challenge=" +
  "a".repeat(43) + "&code_challenge_method=S256";
const back = "http://localhost:4173/cb";

type Answer = Record<string, unknown>;

/** Plays /oauth/authorize: each post takes the next answer. Returns the posted bodies. */
async function server(page: Page, answers: Answer[], more: Record<string, (route: Route) => unknown> = {}): Promise<Answer[]> {
  const posts: Answer[] = [];
  await page.route("**/oauth/authorize", async route => {
    if (route.request().method() !== "POST") return route.fallback();
    const body = route.request().postDataJSON() as Answer;
    posts.push(body);
    const answer = body.answer === "deny" ? { redirect: `${back}?error=access_denied&state=st-1` } : answers.shift() ?? { redirect: `${back}?code=c1&state=st-1` };
    await route.fulfill({ json: answer });
  });
  await page.route(`${back}**`, route => route.fulfill({ contentType: "text/html", body: "<title>back</title><p>app</p>" }));
  await page.route("**/api/auth/challenge", route => route.fulfill({ json: { challenge: "c", difficulty: 0 } }));
  for (const [path, handler] of Object.entries(more)) await page.route(path, route => handler(route));
  return posts;
}

const step = (reason: string, choices: string[], phone: string | null = null, email: string | null = null) =>
  ({ step: { client_id: "shop", url: "https://shop.dalans.ir", reason, choices, email, phone } });

for (const lang of ["en", "fa"] as const) {
  test(`AUTH-60 D a step-up SMS code goes on with the same request (${lang})`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
    const proofs: Answer[] = [];
    const posts = await server(page, [step("method", ["prove_phone"], "+989120000077")], {
      "**/api/auth/sms": route => route.fulfill({ json: { expires_in: 120, retry_in: 60, code_digits: 6 } }),
      "**/api/account/proof": route => { proofs.push(route.request().postDataJSON() as Answer); return route.fulfill({ status: 204 }); },
    });
    await page.goto(`/oauth/authorize?${query}`);

    const card = page.locator(".consent");
    await expect(card.locator("h1")).toContainText("shop.dalans.ir");
    await expect(card).toContainText("+989120000077");
    // A step-up code goes only to the account's own number: no field to type another one.
    await expect(card.locator("#step-contact")).toHaveCount(0);
    await card.locator("button.primary").first().click();
    await page.locator("#step-code").fill("123456");
    await card.locator("button.primary:visible").click();

    await expect(page).toHaveURL(`${back}?code=c1&state=st-1`);
    expect(proofs).toEqual([{ kind: "phone", code: "123456" }]);
    expect(posts.map(post => post.query)).toEqual([query, query]);
  });

  test(`AUTH-60 A and C only the missing contact is asked, never merged (${lang})`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
    const added: Answer[] = [];
    await server(page, [step("account", ["add_email"])], {
      "**/api/auth/email": route => route.fulfill({ json: { expires_in: 600, retry_in: 60, code_digits: 6 } }),
      "**/api/account/email": route => {
        added.push(route.request().postDataJSON() as Answer);
        return added.length === 1
          ? route.fulfill({ status: 409, json: { error: "contact_in_use" } })
          : route.fulfill({ json: { id: 1, name: "Test", email: "sara@example.com" } });
      },
    });
    await page.goto(`/oauth/authorize?${query}`);

    const card = page.locator(".consent");
    // C: one step, the email; no phone field.
    await expect(page.locator("#step-contact")).toHaveAttribute("type", "email");
    await page.locator("#step-contact").fill("sara@example.com");
    await card.locator("button.primary").first().click();
    await page.locator("#step-code").fill("111111");
    await card.locator("button.primary:visible").click();
    await expect(page.locator(".toast").last()).toContainText(lang === "en" ? "another Dalan account" : "حساب دیگری");
    await expect(page).toHaveURL(/\/oauth\/authorize/);

    await card.locator("button.primary:visible").click();
    await expect(page).toHaveURL(`${back}?code=c1&state=st-1`);
    expect(added.every(body => body.no_merge === true)).toBe(true);
  });

  test(`AUTH-69 E cancel returns access_denied with the same state (${lang})`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
    const posts = await server(page, [step("account", ["prove_email", "add_phone"], null, "u@example.com")]);
    await page.goto(`/oauth/authorize?${query}`);

    // Either will do: two ways, then Cancel.
    await expect(page.locator(".consent .row").first().locator("button")).toHaveCount(2);
    await page.locator(".consent button", { hasText: lang === "en" ? "Cancel" : "لغو" }).click();

    await expect(page).toHaveURL(`${back}?error=access_denied&state=st-1`);
    expect(posts.at(-1)?.answer).toBe("deny");
  });
}

test("AUTH-77 an unknown client never sends a guest to the login form or the callback", async ({ page, context }) => {
  await context.addCookies([{ name: "guest", value: "1", url: "http://localhost:4173" }]);
  await page.route("**/oauth/authorize", route => route.request().method() === "POST"
    ? route.fulfill({ status: 400, json: { error: "invalid_client", client_id: "dln_AAAAAAAAAAAAAAAAAAAAAA" } })
    : route.continue());
  await page.goto(`/oauth/authorize?${query}&prompt=none`);
  await expect(page.locator(".consent .facts dd")).toHaveText("dln_AAAAAAAAAAAAAAAAAAAAAA");
  await expect(page.locator("form")).toHaveCount(0);
});

test("AUTH-69 F prompt=none shows no screen with no session", async ({ page, context }) => {
  await context.addCookies([{ name: "guest", value: "1", url: "http://localhost:4173" }]);
  await server(page, [{ redirect: `${back}?error=login_required&state=st-1` }]);
  await page.goto(`/oauth/authorize?${query}&prompt=none`);

  await expect(page).toHaveURL(`${back}?error=login_required&state=st-1`);
});
