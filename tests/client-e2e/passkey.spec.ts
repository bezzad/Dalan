// SITE-55, SITE-56: Dalan's passkey page (its real script, passkey.js) in Chromium with a virtual authenticator, the way the
// owner met it on a Mac (2026-12-03): the browser had the passkey, but no device mark.
import { test, expect, type Page } from "@playwright/test";
import { generateKeyPairSync } from "node:crypto";

test.skip(({ browserName }) => browserName !== "chromium", "the virtual authenticator is Chromium's (CDP)");

/** A platform authenticator with user verification; with `has`, it already holds the owner's passkey "cred1". */
async function authenticator(page: Page, has: boolean) {
  const cdp = await page.context().newCDPSession(page);
  await cdp.send("WebAuthn.enable");
  const { authenticatorId } = await cdp.send("WebAuthn.addVirtualAuthenticator", { options: {
    protocol: "ctap2", transport: "internal", hasResidentKey: true, hasUserVerification: true, isUserVerified: true, automaticPresenceSimulation: true,
  } });
  if (has) {
    const key = generateKeyPairSync("ec", { namedCurve: "P-256" }).privateKey.export({ type: "pkcs8", format: "der" }).toString("base64");
    await cdp.send("WebAuthn.addCredential", { authenticatorId, credential: {
      credentialId: Buffer.from("cred1").toString("base64"), isResidentCredential: true, rpId: "localhost",
      privateKey: key, userHandle: Buffer.from("owner-handle").toString("base64"), signCount: 1,
    } });
  }
}

test("SITE-55 a browser that has the passkey but no mark logs in at once, with no tap", async ({ page }) => {
  await authenticator(page, true);
  await page.goto("/.dalan/passkey?r=%2Fnotes");
  await page.waitForURL("**/passkey-done?by=login");
});

test("SITE-55 a browser with no passkey and no mark goes on to Dalan's login, never to an add button", async ({ page }) => {
  await authenticator(page, false);
  await page.goto("/.dalan/passkey?r=%2Fnotes");
  await page.waitForURL("**/.dalan/passkey/add?r=%2Fnotes");
});

test("SITE-55 a browser with the mark that finds no passkey stays, with Try again and Log in with Dalan", async ({ page, context }) => {
  await context.addCookies([{ name: "mark", value: "1", url: "http://localhost:4173" }]);
  await authenticator(page, false);
  await page.goto("/.dalan/passkey?r=%2Fnotes");
  await expect(page.locator("#add")).toBeVisible();
  await expect(page.locator("#add")).toHaveAttribute("href", "/.dalan/passkey/add?r=%2Fnotes");
  await expect(page.locator("#go")).toHaveText(/Try again/);
  await expect(page).toHaveURL(/\/\.dalan\/passkey\?r=%2Fnotes$/);
});

test("SITE-56 the add page logs in when the password manager already has the passkey, with no error", async ({ page }) => {
  await authenticator(page, true);
  await page.goto("/.dalan/passkey/register?r=%2Fnotes#token1");
  await page.waitForURL("**/passkey-done?by=login");
});

test("SITE-56 the add page makes the passkey at once when there is none", async ({ page }) => {
  await authenticator(page, false);
  await page.goto("/.dalan/passkey/register?r=%2Fnotes#token1");
  await page.waitForURL("**/passkey-done?by=register");
});

/** SITE-59: the browser refuses every new passkey, the way Windows does with no "Windows Hello" choice. */
async function refuseCreate(page: Page) {
  await page.addInitScript(() => {
    navigator.credentials.create = () => Promise.reject(new DOMException("refused", "NotAllowedError"));
  });
}

test.describe("SITE-59 on Windows", () => {
  test.use({ userAgent: "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36" });

  test("SITE-59 a refused passkey on Windows shows the Windows Hello hint", async ({ page }) => {
    await refuseCreate(page);
    await page.goto("/.dalan/passkey/register?r=%2Fnotes#token1");
    await expect(page.locator("#go")).toBeEnabled();
    await expect(page.locator("#hint")).toBeHidden();
    await page.locator("#go").click();
    await expect(page.locator("#error")).toContainText("Cancelled");
    await expect(page.locator("#hint")).toBeVisible();
  });
});

test.describe("SITE-59 on a Mac", () => {
  // Playwright's own Chrome device says Windows; this is a Mac.
  test.use({ userAgent: "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36" });

  test("SITE-59 no Windows hint on other systems", async ({ page }) => {
    await refuseCreate(page);
    await page.goto("/.dalan/passkey/register?r=%2Fnotes#token1");
    await expect(page.locator("#go")).toBeEnabled();
    await page.locator("#go").click();
    await expect(page.locator("#error")).toContainText("Cancelled");
    await expect(page.locator("#hint")).toBeHidden();
  });
});

test("SITE-60 once the owner has a passkey, a browser without it stays on the page with the new-device line", async ({ page, context }) => {
  await context.addCookies([{ name: "add", value: "0", url: "http://localhost:4173" }]);
  await authenticator(page, false);
  await page.goto("/.dalan/passkey?r=%2Fnotes");
  await expect(page.locator("#newdevice")).toBeVisible();
  await expect(page.locator("#go")).toHaveText(/Try again/);
  await expect(page.locator("#add")).toHaveCount(0);
  await expect(page).toHaveURL(/\/\.dalan\/passkey\?r=%2Fnotes$/);
});
