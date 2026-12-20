// Rules: CLI-190, AUTH-56
import assert from "node:assert/strict";
import { test } from "node:test";
import { ApiError } from "../src/api.ts";
import { errorText } from "../src/app.ts";
import { texts } from "../src/i18n.ts";
import { addressLines, appOrigins, chosenScopes, isAppAddress, scopeTexts, wrongAddress } from "../src/oauthApps.ts";
import { previewClaims, previewData, type PolicyValues } from "../src/oauthPolicy.ts";
import { dashboardTarget } from "../src/settings/model.ts";

test("CLI-190 only a complete, case-sensitive app id opens an independent client", () => {
  const user = { builder: "approved" as const, admin: false, has_phone: true, has_password: true, has_github: false, email: null };
  const sub = "dln_AbCdEfGhIjKlMnOpQrS-_Q";
  const path = "/dashboard/apps/" + sub;
  assert.deepEqual(dashboardTarget(path, "", user, false), { section: "apps", path, sub });
  assert.deepEqual(dashboardTarget(path, "", { ...user, builder: "none" }, true), { section: "apps", path: "/dashboard/apps" });
  for (const bad of [path.slice(0, -1), path + "A", path + "/extra", path.replace("_", "."), path.replace("Q", "@")])
    assert.equal(dashboardTarget(bad, "", user, true).notFound, true, bad);
});

test("CLI-190 AUTH-56 keep exact return and logout strings and reject non-loopback HTTP", () => {
  const valid = ["https://site.example/Cb?a=%2F", "https://site.example/cb", "http://localhost:1234",
    "http://127.0.0.1/cb", "http://[::1]:65535?done"];
  assert.deepEqual(addressLines("  " + valid.join("  \r\n") + "\n\n" + valid[0]), valid);
  assert.equal(wrongAddress(valid), null);
  assert.deepEqual(appOrigins({ redirect_uris: valid }), ["https://site.example", "http://localhost:1234", "http://127.0.0.1", "http://[::1]:65535"]);
  for (const bad of ["http://levelwise.example/cb", "http://localhost.example", "http://localhost:0", "http://localhost:123456",
    "http://127.0.0.2", "http://127.1/cb", "http://[::1]:65536", "https://user@site.example", "https:///foo", "https://site.example/#part",
    "https://site.example/ x", "https://site.example/\\x", "https://site.example/" + "x".repeat(2000), "/cb", "custom:app"]) {
    assert.equal(isAppAddress(bad), false, bad);
    assert.equal(wrongAddress([...valid, bad]), bad);
  }
});

test("CLI-190 the preview requires each allowed scope and the separate phone switch", () => {
  const rules: PolicyValues = { account: "ANY_DALAN_ACCOUNT", method: "ANY_SUPPORTED_METHOD", phone: true, maxAge: null, alg: "RS256" };
  const scopes = chosenScopes(["offline_access", "email", "email"]);
  assert.deepEqual(scopes, ["openid", "email", "offline_access"]);
  assert.deepEqual(previewData(rules, scopes), ["dataId", "dataEmail", "dataNoPhone", "dataPolicy"]);
  const claims = previewClaims(rules, "issuer", scopes);
  assert.ok(claims.includes("email_verified") && !claims.includes("phone_number") && !claims.includes("name"));
  assert.ok(!previewClaims({ ...rules, phone: false }, "issuer", ["phone"]).includes("phone_number"));
  assert.deepEqual(previewData(rules, ["openid", "profile", "phone"]), ["dataId", "dataName", "dataPhone", "dataPolicy"]);
});

test("CLI-190 both languages explain each scope and the owner API refusals", () => {
  for (const t of [texts.en, texts.fa]) {
    for (const [scope, key] of Object.entries(scopeTexts)) assert.ok(t[key].includes(scope));
    for (const code of ["invalid_name", "invalid_description", "invalid_client_type", "invalid_scope", "client_type_fixed",
      "invalid_redirect_uri", "invalid_post_logout_redirect_uri", "too_many_addresses", "too_many_apps", "invalid_logo",
      "logo_too_big", "public_client", "app_not_found"]) {
      const key = errorText(new ApiError(400, code));
      assert.notEqual(key, "serverFailed", code);
      assert.ok(t[key]);
    }
  }
});
