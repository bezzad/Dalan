// CLI-121, CLI-122: the sign-up step of the login form (AUTH-51) and "Complete sign-up" after GitHub (AUTH-53).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { errorText } from "../src/app.ts";
import { ApiError } from "../src/api.ts";
import { texts } from "../src/i18n.ts";

const source = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");

test("CLI-121 on signup_required the code step shows username, password and the other way, and sends them", () => {
  const login = source("../src/login.ts");
  assert.match(login, /failure\.code === "signup_required"/);
  assert.match(login, /channel === "sms" \? emailInput\(\) : phoneInput\(\)/);
  assert.match(login, /autocomplete: "new-password"/);
  assert.match(login, /way\.verify\(to, latinDigits\(code\.value\), name\.disabled \? undefined : name\.value, signup\(\)\)/);
  assert.match(source("../src/api.ts"), /\{ phone, code, name, \.\.\.signup \}/);
  assert.equal(errorText(new ApiError(400, "signup_required")), "signupNote");
});

test("CLI-122 /dashboard/profile?signup=1 puts the Complete sign-up card on top, the phone kept with no code", () => {
  const profile = source("../src/settings/profile.ts");
  assert.match(profile, /get\("signup"\) === "1"/);
  assert.match(profile, /\.\.\.\(signup \? \[signupCard\(\)\] : \[\]\), username\(\)/);
  assert.match(profile, /api\.keepPhone\(/);
  assert.match(source("../src/api.ts"), /keepPhone: \(phone: string\) => call<User>\("POST", "\/api\/account\/phone", \{ phone \}\)/);
});

test("CLI-121 CLI-122 the texts exist in Persian and in English", () => {
  for (const key of ["signupNote", "signupTitle", "signupCardNote", "signupSaved"] as const)
    assert.notEqual(texts.fa[key], texts.en[key], key);
});
