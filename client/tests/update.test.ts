// Rule: CLI-124
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { mayReload } from "../src/update.ts";

test("CLI-124 the built service worker carries the hash of the client", () => {
  const worker = readFileSync(new URL("../dist/sw.js", import.meta.url), "utf8");
  assert.doesNotMatch(worker, /__BUILD__/);
  assert.match(worker, /const BUILD = "[0-9a-f]{16}";/);
});

test("CLI-124 the app registers its update check", () => {
  const main = readFileSync(new URL("../src/main.ts", import.meta.url), "utf8");
  assert.match(main, /keepUpdated\(navigator\.serviceWorker\)/);
});

test("CLI-124 a new release reloads the page, but not under a person who is typing", () => {
  assert.equal(mayReload(false, false), true);
  assert.equal(mayReload(true, true), true);
  assert.equal(mayReload(true, false), true);
  assert.equal(mayReload(false, true), false);
});
