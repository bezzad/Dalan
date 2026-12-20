import type { Page } from "@playwright/test";

// One owned site client. Both revisions of the visual comparison get the same data.
export function loginFixture() {
  return {
    clients: [{
      client_id: "mysite", created_at: "2026-12-01T00:00:00Z",
      account_policy: "ANY_DALAN_ACCOUNT", method_policy: "ANY_SUPPORTED_METHOD",
      max_auth_age: null as number | null, phone_allowed: false, id_token_alg: "RS256",
      return_origins: ["http://mysite.localhost", "https://shop.example"],
    }],
    methods: { sms: true, email: true }, fresh_proof_seconds: 600,
    scopes: ["openid", "profile", "email", "phone", "offline_access"],
  };
}

// AUTH-56: an app on its own host. GET responses never carry a secret.
export const appId = "dln_AbCdEfGhIjKlMnOpQrS-_Q";
export const appPath = "/dashboard/apps/" + appId;
export const logoPath = "/oauth/apps/" + appId + "/logo";
export const logo = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=", "base64");

export async function appConsent(page: Page, name: string) {
  await page.route("**" + logoPath, route => route.fulfill({ body: logo, contentType: "image/png" }));
  await page.route("**/oauth/authorize", route => route.request().method() === "POST" ? route.fulfill({ json: { consent: {
    client_id: appId, url: "https://levelwise.example", name: "Ada", scopes: ["openid", "profile"], ask_email: false,
    app_name: name, app_logo: logoPath, app_description: appFixture().description,
  } } }) : route.continue());
}

export function appFixture() {
  return {
    client_id: appId, client_type: "confidential", created_at: "2026-12-01T00:00:00Z",
    name: "Levelwise", description: "Language practice", logo: null as string | null,
    redirect_uris: ["https://levelwise.example/callback", "http://127.0.0.1:8080/callback"],
    post_logout_redirect_uris: ["https://levelwise.example/logout"],
    scopes: ["openid", "profile", "email"], account_policy: "ANY_DALAN_ACCOUNT", method_policy: "ANY_SUPPORTED_METHOD",
    max_auth_age: null as number | null, phone_allowed: false, id_token_alg: "RS256",
  };
}
