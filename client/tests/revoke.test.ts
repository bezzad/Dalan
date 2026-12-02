// CLI-160: the page of a security alert's revoke link (NTF-16).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { texts } from "../src/i18n.ts";
import { pageFor } from "../src/pages.ts";

const source = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");

test("CLI-160 /revoke is a page for everyone and posts the token from after # only when the button is pressed", () => {
  assert.equal(pageFor("/revoke", false), "revoke");
  assert.equal(pageFor("/revoke", true), "revoke");
  const page = source("../src/public.ts");
  assert.match(page, /location\.hash\.slice\(1\)/);
  assert.match(page, /end\.onclick = \(\) => \{[^]*api\.revokeSessions\(token\)/);
  assert.match(source("../src/api.ts"), /"POST", "\/api\/auth\/revoke", \{ token \}/);
  assert.match(source("../../src/Dalan.Host/ClientApp.cs"), /"\/revoke"/);
});

test("CLI-160 the texts exist in Persian and in English and say how many sessions ended", () => {
  for (const key of ["revokeTitle", "revokeText", "revokeButton", "revokeDone"] as const)
    assert.notEqual(texts.fa[key], texts.en[key], key);
  assert.match(texts.fa.revokeDone, /\{n\}/);
  assert.match(texts.en.revokeDone, /\{n\}/);
});
