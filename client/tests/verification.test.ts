// CLI-119, CLI-120: unproven phone and email in the account (AUTH-48, AUTH-49), the name and national id card (AUTH-47).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { errorText } from "../src/app.ts";
import { ApiError } from "../src/api.ts";
import { texts } from "../src/i18n.ts";
import { pageFor } from "../src/pages.ts";

const source = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");

test("CLI-119 an unverified phone is red with Verify, an unverified email has Send the link again", () => {
  const profile = source("../src/settings/profile.ts");
  assert.match(profile, /unverified_phone/);
  assert.match(profile, /class: "unverified"/);
  assert.match(profile, /"verify"/);
  assert.match(profile, /sendLinkAgain/);
  assert.match(source("../public/app.css"), /input\.unverified \{[^}]*var\(--danger\)/);
});

test("CLI-119 /verify-email is a page for everyone and posts the token", () => {
  assert.equal(pageFor("/verify-email", false), "verifyEmail");
  assert.equal(pageFor("/verify-email", true), "verifyEmail");
  assert.match(source("../src/public.ts"), /api\.proveEmailLink\(token\)/);
  assert.match(source("../../src/Dalan.Host/ClientApp.cs"), /"\/verify-email"/);
});

test("CLI-119 CLI-120 the new texts exist in Persian and in English", () => {
  for (const code of ["bad_link", "log_in_to_merge", "bad_national_id", "bad_person_name", "national_id_required",
    "national_id_mismatch", "national_id_unknown", "email_failed", "phone_required"]) {
    const key = errorText(new ApiError(400, code));
    assert.notEqual(key, "failed", code);
    assert.notEqual(texts.fa[key], texts.en[key], code);
  }
  for (const key of ["personTitle", "personNote", "firstName", "lastName", "nationalId", "phoneNotVerified", "emailNotVerifiedNote",
    "sendLink", "sendLinkAgain", "verifyEmailDone"] as const)
    assert.notEqual(texts.fa[key], texts.en[key], key);
});

test("CLI-120 the profile has the name and national id card, saved with PUT /api/account/profile", () => {
  const profile = source("../src/settings/profile.ts");
  assert.match(profile, /api\.saveProfile\(/);
  assert.match(profile, /person\(\), phone\(\), email\(\)/);
  assert.match(source("../src/api.ts"), /"PUT", "\/api\/account\/profile"/);
});
