// Rules: CLI-128
// Pages fit the edges of the screen: the status bar, the notch and the home bar; the bars take the page colour.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { barColors, Theme } from "../src/theme.ts";

const read = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");
const css = read("../public/app.css");
const html = read("../public/index.html");
const manifest = JSON.parse(read("../public/manifest.webmanifest")) as Record<string, string>;
const botManifest = read("../../src/Relay/Dalan.Relay/Bots/BotIconEndpoints.cs");

test("CLI-128 the page may reach under the bars, with the iOS status bar style default", () => {
  assert.match(html, /<meta name="viewport" content="[^"]*viewport-fit=cover/);
  assert.match(html, /<meta name="apple-mobile-web-app-status-bar-style" content="default">/);
});

test("CLI-128 every screen: 12px under the top inset, the bottom the larger of 12px and the home bar, sides at least the insets", () => {
  assert.match(css, /--safe-top: env\(safe-area-inset-top, 0px\);/);
  assert.match(css, /--safe-bottom: env\(safe-area-inset-bottom, 0px\);/);
  assert.match(css, /padding: calc\(12px \+ var\(--safe-top\)\) max\(var\(--gutter\), var\(--safe-right\)\) max\(12px, var\(--safe-bottom\)\) max\(var\(--gutter\), var\(--safe-left\)\);/);
  assert.doesNotMatch(css, /calc\(12px \+ env\(safe-area-inset-bottom\)\)/, "no 12px plus the home bar");
});

test("CLI-128 the installed app on iOS: 16px more at the top, clear of the iOS blur", () => {
  assert.match(css, /@media \(display-mode: standalone\) \{\s*@supports \(-webkit-touch-callout: none\) \{\s*:root \{ --safe-top: calc\(env\(safe-area-inset-top, 0px\) \+ 16px\); \}/);
});

test("CLI-128 screens with their own frame use the insets too", () => {
  assert.match(css, /main\.public > header\.site \{[^}]*margin-block-start: calc\(-12px - var\(--safe-top\)\); padding-block: calc\(12px \+ var\(--safe-top\)\) 12px;/);
  assert.match(css, /footer\.site \{[^}]*padding-block: var\(--space-l\) var\(--safe-bottom\);/);
  assert.match(css, /main\.login \{[^}]*padding-block: calc\(72px \+ var\(--safe-top\)\) max\(32px, var\(--safe-bottom\)\);/);
  assert.match(css, /\.login-corner \{[^}]*inset-block-start: calc\(16px \+ var\(--safe-top\)\);/);
  assert.match(css, /\.menu\.bell \.panel \{[^}]*top: calc\(64px \+ var\(--safe-top\)\);/);
  assert.match(css, /\.toasts \{[^}]*inset-block-end: calc\(16px \+ var\(--safe-bottom\)\);/);
});

test("CLI-128 the bar colours are the page backgrounds of the themes", () => {
  assert.match(css, /:root \{\s*color-scheme: light;\s*--bg: #fafafa;/);
  assert.match(css, /:root\[data-theme="dark"\] \{\s*color-scheme: dark;\s*--bg: #141716;/);
  assert.deepEqual(barColors, { light: "#fafafa", dark: "#141716" });
  assert.match(html, /<meta name="theme-color" content="#fafafa" media="\(prefers-color-scheme: light\)">/);
  assert.match(html, /<meta name="theme-color" content="#141716" media="\(prefers-color-scheme: dark\)">/);
  assert.equal(manifest["theme_color"], "#fafafa");
  assert.equal(manifest["background_color"], "#fafafa");
  assert.match(botManifest, /"standalone", AppGround, "#fafafa", icons\)/, "a bot app: the theme colour of the page");
});

test("CLI-128 the theme colour follows the theme button", () => {
  const values = new Map<string, string>();
  const storage = { getItem: (k: string) => values.get(k) ?? null, setItem: (k: string, v: string) => void values.set(k, v) };
  const bars = [{ content: "" }, { content: "" }];
  const theme = new Theme({ dataset: {} }, storage, false, bars);
  assert.deepEqual(bars.map(b => b.content), ["#fafafa", "#fafafa"]);
  theme.toggle();
  assert.deepEqual(bars.map(b => b.content), ["#141716", "#141716"]);
});
