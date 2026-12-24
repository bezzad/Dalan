// Rules: CLI-170, CLI-171, CON-48
// The guard of docs/UI.md "Buttons and links": no bare, underlined text link anywhere on the site or in the console.
// Every <a> is a link button or one of the listed parts (a menu item, a whole row, a whole card, the logo).
import assert from "node:assert/strict";
import { readdirSync, readFileSync, statSync } from "node:fs";
import { join } from "node:path";
import { test } from "node:test";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("../", import.meta.url));
const read = (path: string) => readFileSync(join(root, path), "utf8");

/** Every .ts file under client/src. */
function sources(dir = "src"): string[] {
  return readdirSync(join(root, dir)).flatMap(name => {
    const path = `${dir}/${name}`;
    if (statSync(join(root, path)).isDirectory()) return sources(path);
    return name.endsWith(".ts") ? [path] : [];
  });
}

/** The text of the props object that starts at `open` (a "{"), braces counted, strings skipped. */
function propsAt(text: string, open: number): string {
  let depth = 0;
  for (let i = open; i < text.length; i++) {
    const c = text[i];
    if (c === '"' || c === "'" || c === "`") {
      const end = text.indexOf(c, i + 1);
      i = end < 0 ? text.length : end;
      continue;
    }
    if (c === "{") depth++;
    if (c === "}" && --depth === 0) return text.slice(open, i + 1);
  }
  return text.slice(open);
}

/** The parts that may be an <a> without the button look; each has its own style in app.css. */
const parts = ["button", "nav", "item", "line", "row-open", "card", "home", "round"];

/** The class an <a> gets: a string, or a known expression that always gives a button or a part. */
function anchorClass(props: string): string | null {
  const literal = /\bclass:\s*"([^"]*)"/.exec(props);
  if (literal) return literal[1]!;
  if (/\bclass:\s*buttonClass\(/.test(props)) return "button";
  if (/\bclass:\s*styled\("button"/.test(props)) return "button";
  // public.ts link(href, label, kind = "nav"): every call passes "nav" or a "button …" class (checked below).
  if (/\bclass:\s*kind\b/.test(props)) return "nav";
  return null;
}

test("CLI-170 every <a> in the client is a link button or a listed part, never a bare text link", () => {
  const bad: string[] = [];
  for (const file of sources()) {
    const text = read(file);
    for (const match of text.matchAll(/h\("a",\s*\{/g)) {
      const props = propsAt(text, match.index! + match[0].length - 1);
      const line = text.slice(0, match.index).split("\n").length;
      const kind = anchorClass(props);
      const tokens = (kind ?? "").split(/\s+/);
      if (!tokens.some(token => parts.includes(token))) bad.push(`${file}:${line} class "${kind ?? ""}"`);
    }
    // An <a> made another way would skip the check above; only the bot's own message text does that (format.ts, CLI-54).
    if (file !== "src/format.ts") assert.doesNotMatch(text, /createElement\("a"\)|innerHTML|insertAdjacentHTML/, file);
  }
  assert.deepEqual(bad, [], "use linkButton() from buttons.ts, or a part listed in docs/UI.md");
});

test("CLI-170 the public link() helper is only a menu item or a button", () => {
  const text = read("src/public.ts");
  for (const call of text.matchAll(/\blink\([^()]*(?:\([^()]*\)[^()]*)*\)/g)) {
    const kind = /,\s*"([^"]*)"\)$/.exec(call[0])?.[1];
    if (kind !== undefined) assert.match(kind, /^(button|nav)\b/, call[0]);
  }
});

test("CLI-170 no button looks like a text link, and nothing is underlined but a bot's own message text", () => {
  const linkLook = /h\("button",\s*\{[^}]*class:\s*"(?:[^"]*\s)?link(?:\s[^"]*)?"/;
  for (const file of sources()) assert.doesNotMatch(read(file), linkLook, file);
  const css = read("public/app.css");
  assert.doesNotMatch(css, /button\.link\b/);
  assert.match(css, /^a \{ color: inherit; text-decoration: none; \}$/m);
  const underlined = [...css.matchAll(/^([^{}\n]+)\{[^}]*text-decoration:\s*underline/gm)].map(m => m[1]!.trim());
  assert.deepEqual(underlined, [".messages a:not(.button)"]);
});

test("CLI-171 Back is one button with an arrow, made by backButton()", () => {
  const helper = read("src/buttons.ts");
  assert.match(helper, /export function backButton\(/);
  assert.match(helper, /export function linkButton\(/);
  for (const file of sources()) {
    const text = read(file);
    // A hand-made "‹ Back" or a text-only Back button skips the arrow and the look.
    assert.doesNotMatch(text, /"‹ "/, file);
    assert.doesNotMatch(text, /h\("button", \{[^}]*\}, t\("(back|stepBack)"\)\)/, file);
  }
  const css = read("public/app.css");
  assert.match(css, /:lang\(fa\) button\.back \.glyph \{ transform: scaleX\(-1\); \}/);
});

test("CLI-171 the rule is written down where every session reads it", () => {
  const ui = readFileSync(new URL("../../docs/UI.md", import.meta.url), "utf8");
  assert.match(ui, /## Buttons and links \(CLI-170, CLI-171\)/);
  const claude = readFileSync(new URL("../../CLAUDE.md", import.meta.url), "utf8");
  assert.match(claude, /no bare text link/i);
});

test("CON-48 the console has no bare text link either", () => {
  const dir = new URL("../../agent/Dalan.Agent/Console/web/", import.meta.url);
  const files = readdirSync(dir).filter(name => /\.(js|html)$/.test(name));
  for (const name of files) {
    const text = readFileSync(new URL(name, dir), "utf8");
    for (const match of text.matchAll(/h\("a",\s*\{/g)) {
      const props = propsAt(text, match.index! + match[0].length - 1);
      assert.match(props, /class:\s*"[^"]*\bbutton\b/, `${name}: an <a> needs class "button"`);
    }
    // The console's logo is its one plain <a>; the AI's own answer (markdown.js) keeps its links, like a bot's message.
    for (const match of text.matchAll(/<a\s[^>]*>/g)) {
      if (name === "markdown.js") continue;
      assert.match(match[0], /class="[^"]*\b(button|brand)\b/, `${name}: ${match[0]}`);
    }
  }
  const css = readFileSync(new URL("app.css", dir), "utf8");
  assert.doesNotMatch(css, /button\.link\b/);
  assert.match(css, /^a \{ color: inherit; text-decoration: none; \}$/m);
});

test("CLI-170 the passkey gate page has no bare text link either", () => {
  const page = readFileSync(new URL("../../src/Sites/Dalan.Sites/Passkeys/PasskeyPage.cs", import.meta.url), "utf8");
  // Its one <a> ("Log in with Dalan") has the look of its second button: a border, round corners, no underline.
  for (const anchor of page.matchAll(/<a\s[^>]*>/g)) assert.match(anchor[0], /class="button second"/, anchor[0]);
  assert.match(page, /UiStyles.Controls/);
  const style = readFileSync(new URL("../../src/Sites/Dalan.Sites/Passkeys/page.css", import.meta.url), "utf8");
  assert.match(style, /\.second\{[^}]*text-decoration:none/);
  assert.doesNotMatch(style, /text-decoration:underline/);
});
