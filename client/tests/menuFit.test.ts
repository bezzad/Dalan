// Rules: CLI-124
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";
import { docLinks } from "../src/listPage.ts";
import { fitShift } from "../src/menuFit.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");

test("CLI-124 a panel past the left edge (Persian phone) moves right; past the right edge moves left", () => {
  // The screenshot: a 340px panel whose right edge is at 244px on a 390px phone.
  assert.equal(fitShift(-96, 244, 390), 104);
  assert.equal(fitShift(200, 440, 390), -58);
  assert.equal(fitShift(20, 260, 390), 0);
  // Wider than the screen: it starts at the margin (its max width is the screen less 16px).
  assert.equal(fitShift(-50, 400, 390), 58);
});

test("CLI-124 every menu is kept inside the screen, once, from the app's start", () => {
  assert.match(source("../src/main.ts"), /keepMenusInside\(\)/);
});

test("CLI-124 the Documentation menu lines are short in both languages", () => {
  for (const kind of ["bots", "apps", "keys"] as const) {
    for (const link of docLinks(kind)) {
      for (const lang of ["fa", "en"] as const) {
        const line = texts[lang][link.text];
        assert.ok(line.length <= 24, `${lang} ${link.text}: ${line}`);
      }
    }
  }
});
