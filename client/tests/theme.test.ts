// Rule: CLI-35
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { Theme, barColors } from "../src/theme.ts";

function fakes() {
  const store = new Map<string, string>();
  const storage = { getItem: (key: string) => store.get(key) ?? null, setItem: (key: string, value: string) => void store.set(key, value) };
  return { root: { dataset: {} as Record<string, string | undefined> }, storage };
}

test("CLI-35 first open follows the device, and nothing is kept yet", () => {
  for (const deviceDark of [false, true]) {
    const { root, storage } = fakes();
    const theme = new Theme(root, storage, deviceDark);
    assert.equal(theme.current, deviceDark ? "dark" : "light");
    assert.equal(root.dataset["theme"], theme.current);
    assert.equal(storage.getItem("dalan.theme"), null);
  }
});

test("CLI-35 the button switches only light and dark, and the choice is kept", () => {
  const { root, storage } = fakes();
  const theme = new Theme(root, storage, false);
  theme.toggle();
  assert.equal(root.dataset["theme"], "dark");
  theme.toggle();
  assert.equal(root.dataset["theme"], "light");
  theme.toggle();
  assert.equal(root.dataset["theme"], "dark");

  // The kept choice wins over the device on the next open.
  const nextOpen = { dataset: {} as Record<string, string | undefined> };
  assert.equal(new Theme(nextOpen, storage, false).current, "dark");
  assert.equal(nextOpen.dataset["theme"], "dark");
});

test("CLI-35 an old kept \"system\" choice follows the device", () => {
  const { root, storage } = fakes();
  storage.setItem("dalan.theme", "system");
  assert.equal(new Theme(root, storage, true).current, "dark");
});

test("CLI-35 theme selection resolves the canonical light and dark colors", () => {
  const css = readFileSync(new URL("../../ui/tokens.css", import.meta.url), "utf8");
  assert.match(css, /:root \{\s*color-scheme: light dark;/);
  assert.match(css, /:root\[data-theme="light"\] \{ color-scheme: light; \}/);
  assert.match(css, /:root\[data-theme="dark"\] \{ color-scheme: dark; \}/);
  const codeColors = /--code-bg: light-dark\(#([0-9a-f]{6}), #([0-9a-f]{6})\)/.exec(css)!;
  for (const codeColor of codeColors.slice(1)) assert.ok(parseInt(codeColor.slice(0, 2), 16) < 0x30);
  assert.ok(css.includes(`--bg: light-dark(${barColors.light}, ${barColors.dark})`));
});
