// Rule: CLI-227
// Rule: CLI-228
import assert from "node:assert/strict";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";

test("CLI-227 CLI-228 the owner sees limits from the server and a localized SVG refusal", () => {
  for (const lang of ["en", "fa"] as const) {
    const words: Record<string, string> = texts[lang];
    assert.equal(words.buttonIcons, lang === "en" ? "Button icons" : "آیکون‌های دکمه");
    assert.match(words.buttonIconFile!, /SVG.*PNG.*\{n\}/);
    assert.match(words.buttonIconFull!, /\{n\}/);
    assert.match(words.buttonIconUnsafe!, lang === "en" ? /shapes/ : /شکل/);
  }
});

import { suggestedName, validName } from "../src/ownerIcons.ts";

test("CLI-228 the suggested name is a valid bot key, custom names must already match", () => {
  assert.equal(suggestedName("GitHub Logo (1).svg"), "github-logo-1");
  for (const file of ["----.svg", "سلام.png", "_1_-x.svg", "A".repeat(90) + ".PNG"])
    assert.ok(validName(suggestedName(file)));
  for (const name of ["", "GitHub", "-test", "_x", "a b", "a/2", "a".repeat(33)]) assert.ok(!validName(name));
  assert.ok(validName("a_2-3"));
});
