// Rules: CLI-191, CLI-192, CLI-197
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { docSectionIds, docsText, examplesAddress, exampleTabs, exampleText, loginDocs } from "../src/loginDocs.ts";
import { accountPolicies, methodPolicies } from "../src/oauthPolicy.ts";

const issuer = "https://login.example.test";
const read = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");

for (const lang of ["fa", "en"] as const) {
  test(`CLI-191 independent app and safe callback instructions in ${lang}`, () => {
    const text = (id: string) => docsText(loginDocs(lang, issuer).filter(s => s.id === id));
    for (const id of ["create-app", "policies"]) assert.ok(text(id).includes("/dashboard/apps"), id);
    for (const id of ["quick-start", "code-pkce"]) {
      for (const field of ["state", "iss", "error"]) assert.ok(text(id).includes("`" + field + "`"), id + field);
    }
    for (const id of ["quick-start", "security"]) assert.ok(text(id).includes("(iss, sub)"), id);
  });

  test(`CLI-191 every section, policy and endpoint appears in ${lang}`, () => {
    const sections = loginDocs(lang, issuer + "/");
    assert.equal(new Set(docSectionIds).size, 23);
    assert.deepEqual(sections.map(section => section.id), docSectionIds);
    for (const section of sections) {
      assert.ok(section.title && section.blocks.length, section.id);
      if (lang === "fa") assert.match(docsText([section]), /\p{Script=Arabic}/u, section.id);
      for (const block of section.blocks) {
        if (block.kind === "table") for (const row of block.rows) assert.equal(row.length, block.head.length, block.label);
      }
    }
    const text = docsText(sections);
    for (const path of ["/.well-known/openid-configuration", "/oauth/authorize", "/oauth/token", "/oauth/userinfo",
      "/oauth/logout", "/oauth/revoke", "/oauth/jwks", "/policy", "/api/oauth/apps"]) {
      assert.ok(text.includes(issuer + path), path);
    }
    assert.doesNotMatch(text, /می~|dalanet\.ir|example\.test\/\//);
    const table = sections.find(s => s.id === "policies")!.blocks.find(b => b.kind === "table" && b.rows.length === 10);
    assert.ok(table?.kind === "table");
    const policies = [...accountPolicies, ...methodPolicies];
    assert.deepEqual(table.rows.map(row => row[0]!.replaceAll("`", "")), policies);
    for (const row of table.rows) {
      const claim = JSON.parse(row.at(-1)!.replaceAll("`", ""));
      assert.equal(claim.account_requirement ?? claim.authentication_requirement, row[0]!.replaceAll("`", ""));
    }
  });
}

test("CLI-191 the page ships the exact sources exercised by Identity tests", () => {
  const examples = JSON.parse(read("../dist" + examplesAddress));
  assert.equal(exampleTabs.length, 5);
  for (const { file } of exampleTabs) {
    const source = read("../examples/sign-in-with-dalan/" + file);
    assert.equal(examples[file], source, file);
    assert.doesNotMatch(exampleText(source, issuer + "/"), /__DALAN_ISSUER__/);
    if (file.startsWith("browser/")) assert.doesNotMatch(source, /client_secret|DALAN_CLIENT_SECRET/i);
  }
  assert.ok(exampleText(examples["browser/index.html"], issuer).includes(issuer));
});

test("CLI-192 showcase entries reference real local files, policies and reference sections", () => {
  const entries = JSON.parse(read("../public/built-with-dalan.json"));
  assert.ok(Array.isArray(entries));
  for (const entry of entries) {
    assert.equal(typeof entry.published, "boolean");
    if (entry.kind === "site" || entry.kind === "game") continue;
    assert.ok(entry.name && entry.host);
    assert.match(entry.logo, /^\/[\w./-]+$/);
    assert.ok(read("../public" + entry.logo).length > 0);
    assert.ok(accountPolicies.includes(entry.account));
    assert.ok(methodPolicies.includes(entry.method));
    assert.ok(docSectionIds.includes(entry.section));
    for (const lang of ["en", "fa"]) assert.ok(entry[lang].line && entry[lang].use && entry[lang].note);
  }
});

test("CLI-197 the showcase publishes Levelwise and Hubertus Pilates with local previews", () => {
  const entries = JSON.parse(read("../public/built-with-dalan.json"));
  const sites = entries.filter((entry: { kind?: string; published: boolean }) => entry.kind === "site" && entry.published);
  for (const host of ["levelwise.dalans.ir", "hubertuspilates.ir"]) {
    assert.equal(sites.filter((site: { host: string }) => site.host === host).length, 1, host);
  }
  for (const site of sites) {
    assert.match(site.image, /^\/showcase\/[\w-]+\.webp$/);
    assert.equal(read("../dist" + site.image).slice(8, 12), "WEBP");
    for (const lang of ["en", "fa"]) {
      const copy = site[lang];
      assert.ok(copy.name && copy.line && copy.alt);
      assert.equal("label" in copy, false, site.host + " " + lang);
      assert.doesNotMatch(copy.line, /دالان|\bDalan\b/i);
    }
  }
});

test("CLI-197 the showcase publishes Valorians as a game with a local preview", () => {
  const entries = JSON.parse(read("../public/built-with-dalan.json"));
  const games = entries.filter((entry: { kind?: string; published: boolean }) => entry.kind === "game" && entry.published);
  assert.deepEqual(games.map((game: { host: string }) => game.host), ["valorians.ir"]);
  assert.equal(read("../dist" + games[0].image).slice(8, 12), "WEBP");
  for (const lang of ["en", "fa"]) {
    const copy = games[0][lang];
    assert.ok(copy.name && copy.line && copy.alt);
    assert.doesNotMatch(copy.line, /دالان|\bDalan\b/i);
  }
});
