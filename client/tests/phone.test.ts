// Rule: CLI-60
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { phoneNumber } from "../src/digits.ts";

test("CLI-60 every usual way to write an Iranian mobile becomes 09…", () => {
  for (const written of [
    "+98 912 345 6789", "+989123456789", "0098-912-345-6789", "98 912 3456789", "(0912) 345 6789",
    "9123456789", "0912 345 6789", "۰۹۱۲ ۳۴۵ ۶۷۸۹", "+۹۸ ۹۱۲ ۳۴۵ ۶۷۸۹", "‎+98 912 345 6789‏",
  ]) {
    assert.equal(phoneNumber(written), "09123456789", written);
  }
});

test("CLI-60 text that is not an Iranian mobile only gets Latin digits", () => {
  assert.equal(phoneNumber(" sara@example.com "), "sara@example.com");
  assert.equal(phoneNumber("+1 555 123 4567"), "+1 555 123 4567");
  assert.equal(phoneNumber("۰۹۱۲"), "0912");
});

test("CLI-60 the login and account screens send the phone through phoneNumber", () => {
  const login = readFileSync(new URL("../src/login.ts", import.meta.url), "utf8");
  const account = readFileSync(new URL("../src/settings/profile.ts", import.meta.url), "utf8");
  assert.match(login, /clean: phoneNumber/);
  assert.match(login, /passwordLogin\(phoneNumber\(/);
  assert.match(login, /devLogin\(phoneNumber\(/);
  assert.match(account, /const number = phoneNumber\(/);
});
