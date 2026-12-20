// Rules: AUTH-73, AUTH-74, CLI-193, CLI-194
// m332: Login with Dalan works the first time. The ID token algorithm on the rules form (AUTH-73, CLI-193) and the exact
// callback URLs, issuer and discovery address in "Connect your app" (AUTH-74).
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";
import { discoveryUrl } from "../src/loginGuide.ts";
import { algOf, changed, idTokenAlgs, idTokenAlgTexts, siteCallbacks, type PolicyValues } from "../src/oauthPolicy.ts";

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

test.skip("CLI-193 claim values and the Verified email recommendation (m332 part 2)", () => {});
test.skip("CLI-194 the quick start (m332 part 4)", () => {});
