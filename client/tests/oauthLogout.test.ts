// AUTH-64: the logout page of Login with Dalan (RP-Initiated Logout 1.0).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { texts } from "../src/i18n.ts";
import { pageFor } from "../src/pages.ts";

const source = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");

test("AUTH-64 /oauth/logout is a page for everyone; it asks first and ends Dalan's session only on Yes", () => {
  assert.equal(pageFor("/oauth/logout", false), "oauthLogout");
  assert.equal(pageFor("/oauth/logout", true), "oauthLogout");
  const page = source("../src/public.ts");
  assert.match(page, /api\.oauthLogout\(query, null\)/);
  assert.match(page, /onclick: \(\) => press\("yes"\)/);
  assert.match(source("../src/api.ts"), /"POST", "\/oauth\/logout", \{ query, answer \}/);
  assert.match(source("../../src/Dalan.Host/ClientApp.cs"), /"\/oauth\/logout"/);
});

test("AUTH-64 the texts exist in Persian and in English, titles and buttons with no full stop", () => {
  for (const lang of ["fa", "en"] as const) {
    for (const key of ["oauthLogoutTitle", "oauthLogoutFrom", "oauthLogoutAsk", "oauthLogoutYes", "oauthLogoutNo", "oauthLogoutDone", "oauthLogoutStayed"] as const) {
      assert.ok(texts[lang][key].length > 0, `${lang}.${key}`);
    }
    for (const key of ["oauthLogoutTitle", "oauthLogoutYes", "oauthLogoutNo"] as const) assert.doesNotMatch(texts[lang][key], /\.$/);
  }
});
