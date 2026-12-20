// Rules: CLI-190, AUTH-67
// The rules of a Login with Dalan client in the dashboard: the five and five choices, what this server cannot do (the same
// truth table as the server's MethodPolicies.IsPossible), the code age field, the live summary and the preview.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";
import {
  accountOf, accountPolicies, accountTexts, changed, forPreview, maxAgeSeconds, methodOf, methodPolicies, methodProblem, methodTexts,
  minutesOf, previewClaims, previewData, previewSteps, summaryKeys, type PolicyValues,
} from "../src/oauthPolicy.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");
const base: PolicyValues = { account: "ANY_DALAN_ACCOUNT", method: "ANY_SUPPORTED_METHOD", maxAge: null, phone: false, alg: "RS256" };

test("CLI-190 the five account requirements and five authentication rules use the server's names", () => {
  assert.deepEqual([...accountPolicies], ["ANY_DALAN_ACCOUNT", "VERIFIED_EMAIL", "VERIFIED_PHONE", "VERIFIED_EMAIL_OR_PHONE", "VERIFIED_EMAIL_AND_PHONE"]);
  assert.deepEqual([...methodPolicies], ["ANY_SUPPORTED_METHOD", "EMAIL_AUTHENTICATION", "PHONE_AUTHENTICATION", "EMAIL_OR_PHONE_AUTHENTICATION", "BOTH_EMAIL_AND_PHONE_AUTHENTICATION"]);
  // Only missing legacy fields have defaults. An unknown rule must never appear as "any".
  assert.equal(accountOf(undefined), "ANY_DALAN_ACCOUNT");
  assert.equal(accountOf("verified_email"), null);
  assert.equal(accountOf("VERIFIED_PHONE"), "VERIFIED_PHONE");
  assert.equal(methodOf("PHONE_AUTHENTICATION"), "PHONE_AUTHENTICATION");
  assert.equal(methodOf("x"), null);
});

test("CLI-190 every choice has a name and one plain line in both languages; names end with no full stop", () => {
  for (const lang of ["fa", "en"] as const) {
    for (const [name, note] of [...Object.values(accountTexts), ...Object.values(methodTexts)]) {
      assert.ok(texts[lang][name].length > 0 && texts[lang][note].length > 0, `${lang} ${name}`);
      assert.doesNotMatch(texts[lang][name], /[.。]$/, `${lang} ${name}`);
    }
    for (const key of ["oauthRulesTitle", "accountReqTitle", "authReqTitle", "previewTitle", "saveRules", "connectTitle", "securityTitle", "maxAgeLabel"] as const)
      assert.doesNotMatch(texts[lang][key], /[.。]$/, `${lang} ${key}`);
  }
});

test("AUTH-67 CLI-190 a method this server cannot do is refused with its reason, as on the server", () => {
  const all = { sms: true, email: true };
  for (const policy of methodPolicies) assert.equal(methodProblem(policy, all), null, policy);
  assert.equal(methodProblem("PHONE_AUTHENTICATION", { sms: false, email: true }), "methNoSms");
  assert.equal(methodProblem("EMAIL_AUTHENTICATION", { sms: true, email: false }), "methNoEmail");
  assert.equal(methodProblem("EMAIL_OR_PHONE_AUTHENTICATION", { sms: false, email: true }), null);
  assert.equal(methodProblem("EMAIL_OR_PHONE_AUTHENTICATION", { sms: false, email: false }), "methNoCodes");
  assert.equal(methodProblem("BOTH_EMAIL_AND_PHONE_AUTHENTICATION", { sms: true, email: false }), "methNoEmail");
  assert.equal(methodProblem("BOTH_EMAIL_AND_PHONE_AUTHENTICATION", { sms: false, email: true }), "methNoSms");
  assert.equal(methodProblem("BOTH_EMAIL_AND_PHONE_AUTHENTICATION", { sms: false, email: false }), "methNoCodes");
  assert.equal(methodProblem("ANY_SUPPORTED_METHOD", { sms: false, email: false }), null);
  const either: PolicyValues = { ...base, method: "EMAIL_OR_PHONE_AUTHENTICATION" };
  assert.equal(forPreview(either, { sms: false, email: true }).method, "EMAIL_AUTHENTICATION");
  assert.equal(forPreview(either, { sms: true, email: false }).method, "PHONE_AUTHENTICATION");
  assert.equal(forPreview(either, all).method, "EMAIL_OR_PHONE_AUTHENTICATION");
  assert.equal(either.method, "EMAIL_OR_PHONE_AUTHENTICATION");
  // The card checks before it calls the server and never saves a refused choice.
  const card = source("../src/oauthCard.ts");
  assert.match(card, /const problem = methodProblem\(now\.method, context\.server\);\n\s*if \(problem\) \{\n\s*toast\(t\(problem\), "error"\);\n\s*return;/);
});

test("CLI-190 the code age is whole minutes; empty is the server's value; anything else is refused", () => {
  assert.equal(maxAgeSeconds(""), null);
  assert.equal(maxAgeSeconds(" 10 "), 600);
  assert.equal(maxAgeSeconds("۱۲"), 720);
  assert.equal(maxAgeSeconds("٧٥", true), 75);
  for (const wrong of ["0", "-5", "1.5", "abc", "1e3", "9999999999"]) assert.equal(maxAgeSeconds(wrong), undefined, wrong);
  assert.equal(minutesOf(600), 10);
  assert.equal(minutesOf(30), 0.5);
});

test("CLI-190 the summary and preview follow the choice (the spec's example)", () => {
  const strict: PolicyValues = { ...base, account: "VERIFIED_EMAIL_AND_PHONE", method: "PHONE_AUTHENTICATION" };
  assert.deepEqual(summaryKeys(strict), ["whoBoth", "howPhone"]);
  assert.equal(texts.en.whoBoth, "Accounts with a verified email and phone");
  assert.match(texts.en.howPhone, /SMS code .* at each login/);
  assert.deepEqual(previewSteps(strict), ["stepLogin", "stepVerifyEmail", "stepVerifyPhone", "stepSmsCode", "stepConsent"]);
  assert.deepEqual(previewSteps(base), ["stepLogin", "stepConsent"]);
  assert.deepEqual(previewSteps({ ...base, account: "VERIFIED_EMAIL_OR_PHONE", method: "BOTH_EMAIL_AND_PHONE_AUTHENTICATION" }),
    ["stepLogin", "stepVerifyEither", "stepEmailCode", "stepSmsCode", "stepConsent"]);
});

test("CLI-190 AUTH-61 the phone is in the claims and the data only when the app may ask for it", () => {
  const off = previewClaims(base, "https://dalanet.ir/");
  assert.ok(!off.includes("phone_number"));
  assert.ok(off.includes("https://dalanet.ir/policy"));
  for (const claim of ["iss", "sub", "aud", "exp", "iat", "auth_time", "acr", "amr", "email_verified"]) assert.ok(off.includes(claim), claim);
  const on = previewClaims({ ...base, phone: true }, "https://dalanet.ir");
  assert.ok(on.includes("phone_number") && on.includes("phone_number_verified"));
  assert.ok(previewData(base).includes("dataNoPhone"));
  assert.ok(previewData({ ...base, phone: true }).includes("dataPhone"));
});

test("AUTH-67 CLI-190 every account rule can combine with every available authentication method", () => {
  for (const account of accountPolicies) for (const method of methodPolicies) {
    const values = { ...base, account, method };
    const [who, how] = summaryKeys(values);
    for (const lang of ["en", "fa"] as const) {
      for (const key of [who, how, ...previewSteps(values), ...previewData(values)]) assert.ok(texts[lang][key]);
    }
    assert.equal(methodProblem(method, { sms: true, email: true }), null);
    assert.ok(!previewClaims(values, "issuer").includes("phone_number"));
  }
});

test("CLI-190 Save is primary only while something changed (CLI-77)", () => {
  assert.equal(changed(base, { ...base }), false);
  assert.equal(changed(base, { ...base, maxAge: 300 }), true);
  assert.equal(changed(base, { ...base, phone: true }), true);
  assert.equal(changed(base, { ...base, method: "EMAIL_AUTHENTICATION" }), true);
});

test("CLI-190 the card: radio cards, the shared helpers, the owner's own client only", () => {
  const card = source("../src/oauthCard.ts");
  for (const helper of ['from "./field.ts"', 'from "./settings/row.ts"', 'from "./toast.ts"']) assert.ok(card.includes(helper), helper);
  assert.match(card, /class: \["radio-card", "choice"/);
  assert.match(card, /role: "radiogroup"/);
  assert.match(card, /role: "status", "aria-live": "polite"/);
  assert.match(card, /api\.setLoginRules\(/);
  // The app's page shows it only for a client of this site (the server answers only the owner's clients).
  const page = source("../src/appPage.ts");
  assert.match(page, /clients\.clients\.find\(each => each\.client_id === site\.name\)/);
  assert.match(page, /loginRules\(\{/);
  assert.match(page, /connectBlock\(t, siteUrl,/);
  // New secret still asks first.
  assert.match(page, /ask\(t, t\("newSecretConfirm"\)/);
});
