// Rules: CLI-110, CLI-24, CLI-39, CLI-49
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";
import { docLinks } from "../src/listPage.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");

test("CLI-110 the Documentation menu points only to this site's public guides and llms.txt", () => {
  assert.deepEqual(docLinks("bots").map(link => link.href), ["/guide/bot", "/guide/console", "/llms.txt"]);
  assert.deepEqual(docLinks("apps").map(link => link.href), ["/guide/site", "/guide/domain", "/guide/console", "/guide/login", "/llms.txt"]);
  assert.deepEqual(docLinks("keys").map(link => link.href), ["/llms.txt", "/guide/bot", "/guide/site", "/guide/console"]);
  for (const kind of ["bots", "apps", "keys"] as const) {
    for (const link of docLinks(kind)) {
      assert.ok(link.href.startsWith("/"), "never a foreign host (rule 7)");
      for (const lang of ["fa", "en"] as const) assert.ok(texts[lang][link.text].length > 0, `${lang} ${link.text}`);
    }
  }
});

test("CLI-110 no dashboard list or bot page shows setup steps, commands of a guide or code samples", () => {
  for (const file of ["../src/builder.ts", "../src/apps.ts", "../src/agents.ts"]) {
    const code = source(file);
    for (const banned of ["stepCards", "tabbed", "botRunSteps", "botCliCode", "botMcpSamples", "installCommands", "serviceCommands",
      "loginCommand", "guideRun", "step1Title", "makeLoginKey"]) {
      assert.doesNotMatch(code, new RegExp(`\\b${banned}\\b`), `${file} has ${banned}`);
    }
    // Each list page has the two actions and the empty state.
    for (const part of ["newButton(", "docsMenu(", "emptyState("]) assert.ok(code.includes(part), `${file} has ${part}`);
  }
});

test("CLI-110 the new words exist in both languages; titles and buttons end with no full stop (CLI-44)", () => {
  for (const lang of ["fa", "en"] as const) {
    const words = texts[lang];
    for (const key of ["newBot", "newApp", "newKey", "createApp", "documentation", "botsEmptyTitle", "appsEmptyTitle", "docsLlms"] as const) {
      assert.ok(words[key].length > 0, `${lang} ${key}`);
      assert.doesNotMatch(words[key], /[.。]$/, `${lang} ${key}`);
    }
    for (const key of ["botsEmptyText", "appsEmptyText", "keysEmptyText", "appMadeNote", "tokenNext"] as const) {
      assert.ok(words[key].length > 20, `${lang} ${key}`);
    }
  }
  assert.doesNotMatch(texts.fa.newApp + texts.fa.appsEmptyTitle, /اپ/, "Persian says برنامه (CLI-43)");
});

test("CLI-24 CLI-39 CLI-49 the empty lists are the empty state, and a bot's page has no run guide", () => {
  assert.match(source("../src/builder.ts"), /emptyState\("bots", t\("botsEmptyTitle"\)/);
  assert.match(source("../src/apps.ts"), /emptyState\("apps", t\("appsEmptyTitle"\)/);
  assert.doesNotMatch(source("../src/builder.ts"), /runCard|runTelegram|runMcp/);
});
