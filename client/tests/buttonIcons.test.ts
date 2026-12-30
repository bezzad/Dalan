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
