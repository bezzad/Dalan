// Rules: CLI-203, CLI-41, CLI-43, CLI-44
// The title and description of each public page, in both languages, and the file the host reads them from.
import assert from "node:assert/strict";
import { existsSync, readFileSync } from "node:fs";
import { test } from "node:test";
import { heads, pageTitle } from "../src/heads.ts";
import { pageFor } from "../src/pages.ts";

const all = Object.entries(heads);

test("CLI-203 each public page has a title of its own in each language, and a Persian description", () => {
  assert.equal(all.length, 14);
  for (const values of [all.map(([, head]) => head.fa.title), all.map(([, head]) => head.en.title), all.map(([, head]) => head.fa.description)]) {
    assert.equal(new Set(values).size, all.length);
  }
  for (const [path, head] of all) {
    assert.notEqual(pageFor(path, false), "notFound", path);
    assert.match(head.fa.title, /[\u0600-\u06ff]/, path);
    assert.ok(head.fa.description.length >= 40 && head.fa.description.length <= 170, `${path}: ${head.fa.description.length}`);
    // CLI-41, CLI-44
    assert.doesNotMatch(head.en.title, /iran|[\u0600-\u06ff]/i, path);
    for (const title of [head.fa.title, head.en.title]) assert.doesNotMatch(title, /[.۔]$/, path);
    // CLI-43: the glossary says «جدید», not «تازه».
    assert.doesNotMatch(head.fa.title + head.fa.description, /تازه|ویترین/, path);
    if (head.image) assert.ok(existsSync(new URL(`../public${head.image}`, import.meta.url)), head.image);
  }
});

test("CLI-203 a page without a head of its own keeps the plain title", () => {
  assert.equal(pageTitle("/console", "en"), heads["/console"]!.en.title);
  for (const path of ["/dashboard", "/@mofidbot", "/privacy-preferences", "/constructor"]) assert.equal(pageTitle(path, "fa"), null, path);
});

test("CLI-203 the build writes the Persian heads for the host", () => {
  const built = JSON.parse(readFileSync(new URL("../dist/heads.json", import.meta.url), "utf8"));
  assert.deepEqual(built, Object.fromEntries(all.map(([path, { fa, image }]) => [path, { ...fa, ...(image ? { image } : {}) }])));
});
