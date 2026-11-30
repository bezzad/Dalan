// Rules: CLI-143
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";

const src = new URL("../src/", import.meta.url).pathname;
const files = (dir: string): string[] => readdirSync(dir, { withFileTypes: true })
  .flatMap(entry => entry.isDirectory() ? files(join(dir, entry.name)) : entry.name.endsWith(".ts") ? [join(dir, entry.name)] : []);

test("CLI-143 the app never opens the browser's own confirm, alert or prompt box", () => {
  for (const file of files(src)) {
    const code = readFileSync(file, "utf8").replace(/^\s*(\/\/|\*).*$/gm, "");
    assert.doesNotMatch(code, /(^|[^\w.])(window\.)?(confirm|alert|prompt)\(/m, file);
  }
});

test("CLI-143 every question before a step with no way back is Dalan's own box", () => {
  const all = files(src).map(file => readFileSync(file, "utf8")).join("\n");
  const confirms = (Object.keys(texts.en) as string[]).filter(key => key.endsWith("Confirm"));
  assert.ok(confirms.length >= 15);
  for (const key of confirms) assert.match(all, new RegExp(`ask\\(t, \`?\\$?\\{?t\\("${key}"\\)`), key);
});

test("CLI-143 the box is a modal in the page's language: Cancel and the step's own word", () => {
  const ask = readFileSync(join(src, "ask.ts"), "utf8");
  assert.match(ask, /h\("dialog", \{ class: "modal ask"/);
  assert.match(ask, /t\("cancel"\)/);
  assert.match(ask, /cancel\.focus\(\)/);
  assert.match(ask, /track\(/);
  assert.equal(texts.en.goOn, "Continue");
  assert.equal(texts.fa.goOn, "ادامه");
});
