// Rule: CLI-63
// Rule: CLI-186
import assert from "node:assert/strict";
import { test } from "node:test";
import { clearNext, loginTarget, peekNext, rememberNext, safeNext, takeNext } from "../src/next.ts";

function storage(): Storage {
  const saved = new Map<string, string>();
  return {
    getItem: key => saved.get(key) ?? null,
    setItem: (key, value) => void saved.set(key, value),
    removeItem: key => void saved.delete(key),
  } as Storage;
}

test("CLI-63 an internal path is accepted", () => {
  assert.equal(safeNext("/guide/site"), "/guide/site");
  assert.equal(safeNext("/bots/new?x=1"), "/bots/new?x=1");
  assert.equal(safeNext("/@weather_bot"), "/@weather_bot");
});

test("CLI-63 anything that can leave the site is ignored", () => {
  for (const bad of ["//evil.example", "https://evil.example", "/\\evil.example", "javascript:alert(1)", "evil", "", "/a\\b",
    "/a\nb", "/" + "x".repeat(2048), null, undefined]) {
    assert.equal(safeNext(bad), null, String(bad));
  }
});

test("CLI-63 the kept path is taken once and cleared", () => {
  const store = storage();
  rememberNext("/guide/site", 600, store);
  assert.equal(takeNext(store), "/guide/site");
  assert.equal(takeNext(store), null);
});

test("CLI-63 a bad path is not kept", () => {
  const store = storage();
  rememberNext("//evil.example", 600, store);
  assert.equal(takeNext(store), null);
});

test("CLI-63 storage that fails keeps nothing and never throws", () => {
  const broken = { getItem() { throw new Error("no"); }, setItem() { throw new Error("no"); }, removeItem() { throw new Error("no"); } } as unknown as Storage;
  rememberNext("/guide/site", 600, broken);
  clearNext(broken);
  assert.equal(takeNext(broken), null);
});

test("CLI-63 the login goes to ?next=, else the kept path, else stays where it started, / too", () => {
  assert.equal(loginTarget("/", "?next=/guide/site", null), "/guide/site");
  assert.equal(loginTarget("/", "", "/apps"), "/apps");
  assert.equal(loginTarget("/", "?next=/guide/site", "/apps"), "/guide/site");
  assert.equal(loginTarget("/", "?next=//evil.example", null), "/");
  assert.equal(loginTarget("/", "", null), "/");
  assert.equal(loginTarget("", "", null), "/");
  assert.equal(loginTarget("/guide/site", "", null), "/guide/site");
  assert.equal(loginTarget("/@weather_bot", "", null), "/@weather_bot");
});

test("CLI-186 the kept path ends after its seconds and is cleared", () => {
  const store = storage();
  rememberNext("/@weather_bot", 600, store, 1_000);
  assert.equal(peekNext(store, 1_000 + 599_000), "/@weather_bot");
  assert.equal(takeNext(store, 1_000 + 600_000), null);
  assert.equal(store.getItem("dalan.next"), null);
  // Nothing kept, the login from the landing page stays there.
  assert.equal(loginTarget("/", "", takeNext(store)), "/");
});

test("CLI-186 peek does not take; clear forgets; no seconds keeps nothing", () => {
  const store = storage();
  rememberNext("/guide/site", 600, store);
  assert.equal(peekNext(store), "/guide/site");
  assert.equal(peekNext(store), "/guide/site");
  clearNext(store);
  assert.equal(takeNext(store), null);
  rememberNext("/guide/site", 0, store);
  assert.equal(takeNext(store), null);
});

test("CLI-186 an old plain value (no end time) is ignored", () => {
  const store = storage();
  store.setItem("dalan.next", "/@weather_bot");
  assert.equal(takeNext(store), null);
  store.setItem("dalan.next", JSON.stringify({ path: "//evil.example", until: Date.now() + 60_000 }));
  assert.equal(takeNext(store), null);
});
