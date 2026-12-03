// Rules: CLI-162, CON-38
// The console guide: its address, the console site's name and the one ready command (CON-28).
import assert from "node:assert/strict";
import { test } from "node:test";
import { consoleGuidePath, consoleSetupCommand, consoleSiteName } from "../src/consoleGuide.ts";
import { texts } from "../src/i18n.ts";
import { docLinks } from "../src/listPage.ts";
import { pageFor } from "../src/pages.ts";

test("CLI-162: the console guide is a public page linked from My apps", () => {
  assert.equal(consoleGuidePath, "/guide/console");
  assert.equal(pageFor("/guide/console", true), "guideConsole");
  assert.equal(pageFor("/guide/console", false), "guideConsole");
  assert.ok(docLinks("apps").some(link => link.href === consoleGuidePath));
});

test("CLI-162: the name is the user's site name with pc, and the command names it", () => {
  assert.equal(consoleSiteName({ username: "sara", name: "Sara" }), "sarapc");
  assert.equal(consoleSiteName({ username: null, name: "" }), "mysitepc");
  assert.equal(consoleSiteName({ username: "abcdefghijklmnopqrstuvwxyz", name: "" }), "abcdefghijklmnopqrpc");
  assert.equal(consoleSetupCommand("sarapc"), "dalan console setup --name sarapc");
});

test("CLI-162: every text of the guide is in both languages", () => {
  for (const key of ["consoleButton", "guideConsoleTitle", "consoleStepSetup", "consolePasskeyNote", "consoleOpen"] as const) {
    assert.ok(texts.fa[key].length > 0 && texts.en[key].length > 0, key);
  }
});

test("CON-38: the guide names no coding product", () => {
  for (const lang of ["fa", "en"] as const) {
    for (const [key, value] of Object.entries(texts[lang])) {
      if (/console/i.test(key)) assert.ok(!/claude[ -]?code/i.test(String(value)), `${lang}.${key}`);
    }
  }
});
