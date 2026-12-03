// Rules: CLI-162, CLI-164, CLI-174, CON-38
// The console guide: its address, the console site's name and the one ready command (CON-28).
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { test } from "node:test";
import { consoleGuidePath, consoleNameCandidates, consoleSetupCommand, consoleSiteOf } from "../src/consoleGuide.ts";
import { texts } from "../src/i18n.ts";
import { docLinks } from "../src/listPage.ts";
import { pageFor } from "../src/pages.ts";

test("CLI-162: the console guide is a public page linked from My apps", () => {
  assert.equal(consoleGuidePath, "/guide/console");
  assert.equal(pageFor("/guide/console", true), "guideConsole");
  assert.equal(pageFor("/guide/console", false), "guideConsole");
  assert.ok(docLinks("apps").some(link => link.href === consoleGuidePath));
});

test("CLI-164: the suggested names say what it is, never the user's name", () => {
  const names = consoleNameCandidates();
  assert.deepEqual(names.slice(0, 4), ["console", "shell", "terminal", "console2"]);
  for (const name of names) assert.match(name, /^[a-z][a-z0-9]{2,19}$/, name);
  assert.equal(consoleSetupCommand("shell"), "dalan console setup --name shell");
});

test("CLI-164: a site with the passkey login is the user's console", () => {
  const site = (name: string, login_mode: "off" | "passkey") => ({ id: 1, name, url: `https://${name}.x`, online: true, login_mode });
  assert.equal(consoleSiteOf(null), null);
  assert.equal(consoleSiteOf({ domain: "x", scheme: "https", tunnel_url: "", sites: [site("blog", "off")] }), null);
  assert.equal(consoleSiteOf({ domain: "x", scheme: "https", tunnel_url: "", sites: [site("blog", "off"), site("terminal", "passkey")] })?.name, "terminal");
});

test("CLI-162: every text of the guide is in both languages", () => {
  for (const key of ["consoleButton", "guideConsoleTitle", "consoleStepSetup", "consolePasskeyNote", "consoleOpen", "consoleHave", "consoleHaveOnline", "consoleHaveOffline"] as const) {
    assert.ok(texts.fa[key].length > 0 && texts.en[key].length > 0, key);
  }
});

test("CON-38: the guide names no coding product", () => {
  for (const lang of ["fa", "en"] as const) {
    for (const [key, value] of Object.entries(texts[lang])) {
      if (/console/i.test(key)) assert.ok(!/claude[ -]?code/i.test(String(value)), `${lang}.${key}`);
    }
  }
});

test("CLI-174: a status box's button is never inside its sentence, and it is small", () => {
  const src = new URL("../src/", import.meta.url);
  for (const file of readdirSync(src).filter(name => name.endsWith(".ts") && name !== "flow.ts")) {
    const code = readFileSync(new URL(file, src), "utf8");
    assert.ok(!/h\("span", \{ class: "ready-text" \}/.test(code), `${file}: use readyView(text, action) from flow.ts`);
  }
  const css = readFileSync(new URL("../public/app.css", import.meta.url), "utf8");
  assert.match(css, /\.waiting button, \.waiting a\.button \{ min-height: 32px;/);
  assert.match(css, /\.console-have \{ margin-block-end: var\(--space-l\); \}/);
  const ui = readFileSync(new URL("../../docs/UI.md", import.meta.url), "utf8");
  assert.match(ui, /## Note and status boxes \(CLI-174\)/);
});
