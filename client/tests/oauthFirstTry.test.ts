// Rules: AUTH-73, AUTH-74, CLI-193, CLI-194
// m332: Login with Dalan works the first time. The ID token algorithm on the rules form (AUTH-73, CLI-193) and the exact
// callback URLs, issuer and discovery address in "Connect your app" (AUTH-74).
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";
import { docsText, loginDocs } from "../src/loginDocs.ts";
import { discoveryUrl } from "../src/loginGuide.ts";
import {
  algOf, changed, emailRecommendation, idTokenAlgs, idTokenAlgTexts, policyClaimSample, siteCallbacks, type PolicyValues,
} from "../src/oauthPolicy.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");
const base: PolicyValues = { account: "ANY_DALAN_ACCOUNT", method: "ANY_SUPPORTED_METHOD", maxAge: null, phone: false, alg: "RS256" };

test("AUTH-73 CLI-193 the ID token algorithm is RS256 (recommended) or ES256, and a change enables Save", () => {
  assert.deepEqual([...idTokenAlgs], ["RS256", "ES256"]);
  // A client from before the field is listed keeps what the server says; a missing field is the old ES256.
  assert.equal(algOf(undefined), "ES256");
  assert.equal(algOf("RS256"), "RS256");
  assert.equal(algOf("PS256"), null);
  assert.equal(changed(base, { ...base, alg: "ES256" }), true);
  assert.equal(changed(base, { ...base }), false);
  for (const lang of ["fa", "en"] as const) {
    for (const [name, note] of Object.values(idTokenAlgTexts)) {
      assert.ok(texts[lang][name].length > 0 && texts[lang][note].length > 0, `${lang} ${name}`);
      assert.doesNotMatch(texts[lang][name], /[.。]$/, `${lang} ${name}`);
    }
    assert.doesNotMatch(texts[lang].idTokenAlgTitle, /[.。]$/);
  }
  assert.match(texts.en[idTokenAlgTexts.RS256[0]], /RS256/);
  assert.match(texts.en[idTokenAlgTexts.RS256[0]], /recommended/i);
  // The form sends it with the other rules.
  assert.match(source("../src/api.ts"), /id_token_alg: rules\.alg/);
});

test("AUTH-74 a site client's callback URLs, the issuer and the discovery address are shown exactly", () => {
  assert.deepEqual(siteCallbacks(["https://shop.dalans.ir", "https://shop.example"]),
    ["https://shop.dalans.ir/…", "https://shop.example/…", "http://localhost:<port>/…"]);
  assert.equal(discoveryUrl("https://dalanet.ir/"), "https://dalanet.ir/.well-known/openid-configuration");
  for (const lang of ["fa", "en"] as const) {
    for (const key of ["callbackUrls", "issuerLabel", "discovery"] as const) {
      assert.ok(texts[lang][key].length > 0, `${lang} ${key}`);
      assert.doesNotMatch(texts[lang][key], /[.。]$/, `${lang} ${key}`);
    }
    assert.ok(texts[lang].callbackSiteNote.length > 0 && texts[lang].callbackAppNote.length > 0);
  }
  assert.match(texts.en.callbackAppNote, /exact/i);
  assert.match(texts.en.callbackAppNote, /slash/i);
  const card = source("../src/oauthCard.ts");
  assert.match(card, /t\("issuerLabel"\)/);
  assert.doesNotMatch(card, /"returnHosts"/);
});

test("CLI-193 each account choice shows its claim value, and the preview a sample policy claim", () => {
  const card = source("../src/oauthCard.ts");
  // The exact value next to the name, left to right.
  assert.match(card, /choiceCard\(`account-\$\{context\.site\}`, policy,[\s\S]*?\}, policy\);/);
  assert.match(card, /h\("code", \{ dir: "ltr" \}, code\)/);
  const sample = JSON.parse(policyClaimSample({ ...base, account: "VERIFIED_EMAIL", method: "EMAIL_AUTHENTICATION" }, "https://dalanet.ir/"));
  assert.deepEqual(Object.keys(sample), ["https://dalanet.ir/policy"]);
  assert.deepEqual(sample["https://dalanet.ir/policy"], {
    account_requirement: "VERIFIED_EMAIL", account_satisfied: true, authentication_requirement: "EMAIL_AUTHENTICATION",
    authentication_satisfied: true, email_verified: true, phone_verified: false,
  });
  const both = JSON.parse(policyClaimSample({ ...base, account: "VERIFIED_EMAIL_AND_PHONE" }, "https://dalanet.ir"))["https://dalanet.ir/policy"];
  assert.equal(both.email_verified && both.phone_verified, true);
});

test("CLI-193 with the email scope, Verified email is recommended; the button picks it", () => {
  assert.equal(emailRecommendation("ANY_DALAN_ACCOUNT", ["openid", "email"]), "VERIFIED_EMAIL");
  assert.equal(emailRecommendation("VERIFIED_EMAIL_OR_PHONE", ["openid", "email"]), "VERIFIED_EMAIL");
  // Keep the phone the owner asked for.
  assert.equal(emailRecommendation("VERIFIED_PHONE", ["openid", "email"]), "VERIFIED_EMAIL_AND_PHONE");
  assert.equal(emailRecommendation("VERIFIED_EMAIL", ["openid", "email"]), null);
  assert.equal(emailRecommendation("VERIFIED_EMAIL_AND_PHONE", ["openid", "email"]), null);
  assert.equal(emailRecommendation("ANY_DALAN_ACCOUNT", ["openid", "profile"]), null);
  for (const lang of ["fa", "en"] as const) {
    for (const key of ["recommendEmail", "recommendEmailButton", "dalanAccountNote"] as const) assert.ok(texts[lang][key].length > 0, `${lang} ${key}`);
    assert.doesNotMatch(texts[lang].recommendEmailButton, /[.。]$/);
    assert.match(texts[lang].dalanAccountNote, /dalan_account/);
  }
  const card = source("../src/oauthCard.ts");
  // The note is one box with its one small button after the text (CLI-174).
  assert.match(card, /readyView\(t\("recommendEmail"\)/);
});
for (const lang of ["en", "fa"] as const) {
  test(`CLI-194 a copyable server setup, six checks, recipes and fixes in ${lang}`, () => {
    const issuer = "https://login.example.test";
    const quick = loginDocs(lang, issuer + "/").find(section => section.id === "quick-start")!;
    const text = docsText([quick]);
    const env = quick.blocks.find(b => b.kind === "code" && b.code.startsWith("DALAN_ISSUER="));
    assert.ok(env?.kind === "code");
    assert.ok(env.code.includes("DALAN_ISSUER=" + issuer + "\n"));
    assert.match(env.code, /^DALAN_CLIENT_SECRET=$/m);
    assert.match(env.code, /^DALAN_CLIENT_ID=$/m);
    assert.match(env.code, /^DALAN_REDIRECT_URI=https:\/\/shop\.example\//m);
    assert.ok(quick.blocks.some(b => b.kind === "steps" && b.items.length === 6));
    assert.ok(quick.blocks.some(b => b.kind === "table" && b.head.length === 3 && b.rows.length >= 5));
    const llms = source("../../src/Admin/Dalan.Admin/PublicPages/llms.txt");
    for (const term of ["PocketBase", "/api/oauth2-redirect", "Auth.js", "openid-client", "Authlib", "S256",
      "RS256", "VERIFIED_EMAIL", "account_requirement", "dalan_account", "invalid_client", "invalid_redirect_uri",
      "code_verifier", "login_required", "email_verified", "DALAN_CLIENT_SECRET"]) {
      assert.ok(text.includes(term), term);
      assert.ok(llms.includes(term), term);
    }
  });
}
