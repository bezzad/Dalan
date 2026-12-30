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

import { ButtonIcons } from "../src/buttonIcons.ts";

test("CLI-231 lazy, bounded and bot-scoped even while old pictures are in flight", async () => {
  const urls: string[] = [];
  let release!: () => void;
  const wait = new Promise<void>(resolve => { release = resolve; });
  const icons = Array.from({ length: 8 }, (_, i) => ({
    name: String(i), tint: true, url: "/button-icons/4/" + String(i).repeat(22) + ".png",
  }));
  let version = 1;
  let lists = 0;
  const store = new ButtonIcons(async () => { lists++; return { version, icons: version === 1 ? icons : [] }; },
    async url => { urls.push(url); await wait; return {} as HTMLImageElement; });
  await store.refresh(4);
  await store.refresh(4, 1);
  await store.refresh(5);
  assert.equal(lists, 2);
  assert.equal(urls.length, 0);
  assert.equal(store.get(5, "0"), undefined);
  for (let n = 0; n < 30; n++) store.get(4, "0");
  for (let n = 1; n < 7; n++) store.get(4, String(n));
  assert.deepEqual(urls, icons.slice(0, 4).map(i => i.url));
  version++;
  await store.refresh(4, version);
  release();
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(urls.length, 4);
  assert.equal(store.get(4, "0"), undefined);
});

test("CLI-231 forgetting a locked bot invalidates even a late list, without affecting a new request", async () => {
  const icons = [{ name: "logo", tint: false, url: "/button-icons/4/abcdefghijklmnopqrstuv.png" }];
  let finish!: () => void;
  const wait = new Promise<void>(resolve => { finish = resolve; });
  let calls = 0, loads = 0;
  const store = new ButtonIcons(async () => {
    if (++calls === 1) { await wait; return { version: 1, icons }; }
    return { version: 2, icons: [] };
  }, async () => { loads++; return {} as HTMLImageElement; });
  const first = store.refresh(4);
  store.forget(4);
  const second = store.refresh(4);
  finish();
  await Promise.all([first, second]);
  store.get(4, "logo");
  assert.equal(calls, 2);
  assert.equal(loads, 0);
});
