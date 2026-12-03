// Rules: CLI-128
// The bot's status light on its icon: green online, orange slow, red offline; the lists change only the lights.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";

/** Just enough of the DOM for the light, run in Node. */
class FakeElement {
  readonly tag: string;
  readonly attributes = new Map<string, string>();
  readonly children: (FakeElement | string)[] = [];
  constructor(tag: string) { this.tag = tag; }
  get hidden(): boolean { return this.attributes.has("hidden"); }
  set hidden(value: boolean) { if (value) this.attributes.set("hidden", ""); else this.attributes.delete("hidden"); }
  setAttribute(name: string, value: string): void { this.attributes.set(name, value); }
  getAttribute(name: string): string | null { return this.attributes.get(name) ?? null; }
  addEventListener(): void {}
  append(...nodes: (FakeElement | string)[]): void { this.children.push(...nodes); }
}
Object.assign(globalThis, { document: { createElement: (tag: string) => new FakeElement(tag) } });

const { lightState, statusLight, updateLights, withLight } = await import("../src/light.ts");
const { Language } = await import("../src/i18n.ts");

const words = { lightOn: "Online", lightSlow: "Slow", lightOff: "Offline" } as const;
const t = (key: keyof typeof words) => words[key];
const fake = (element: HTMLElement) => element as unknown as FakeElement;

test("CLI-128 green when online, orange when slow, red when offline, with the words as label and title", () => {
  assert.equal(lightState({ online: true, slow: false }), "on");
  assert.equal(lightState({ online: true, slow: true }), "slow");
  assert.equal(lightState({ online: false, slow: true }), "off");

  const light = statusLight(t, { online: true, slow: true });
  const element = fake(light.element);
  assert.equal(element.getAttribute("class"), "light slow");
  assert.equal(element.getAttribute("aria-label"), "Slow");
  assert.equal(element.getAttribute("title"), "Slow");
  assert.equal(element.getAttribute("role"), "img");
  assert.ok(!element.hidden);

  light.update({ online: false, slow: false });
  assert.equal(element.getAttribute("class"), "light off");
  assert.equal(element.getAttribute("aria-label"), "Offline");
  light.update({ online: true, slow: false });
  assert.equal(element.getAttribute("class"), "light on");
  assert.equal(element.getAttribute("title"), "Online");
});

test("CLI-128 the chat header's light is hidden until the first status", () => {
  const light = statusLight(t);
  assert.ok(fake(light.element).hidden);

  light.update({ online: false });
  assert.ok(!fake(light.element).hidden);
});

test("CLI-128 the light sits on the icon", () => {
  const icon = new FakeElement("img") as unknown as HTMLElement;
  const light = statusLight(t, { online: true, slow: false });
  const face = fake(withLight(icon, light));

  assert.equal(face.getAttribute("class"), "face lit");
  assert.deepEqual(face.children, [icon, light.element]);
});

test("CLI-128 asking again changes only the lights of the bots shown", () => {
  const shop = statusLight(t, { online: true, slow: false });
  const news = statusLight(t, { online: true, slow: false });
  type Shown = { id: number; online: boolean; slow: boolean };
  const lights = new Map<number, (bot: Shown) => void>([[1, shop.update], [2, news.update]]);

  updateLights(lights, [{ id: 1, online: false, slow: false }, { id: 2, online: true, slow: true }, { id: 3, online: true, slow: false }]);

  assert.equal(fake(shop.element).getAttribute("class"), "light off");
  assert.equal(fake(news.element).getAttribute("class"), "light slow");
});

test("CLI-128 the words in both languages", () => {
  const storage = (lang: string) => ({ getItem: () => lang, setItem: () => {} });
  const en = new Language({ lang: "", dir: "" }, storage("en"));
  const fa = new Language({ lang: "", dir: "" }, storage("fa"));

  assert.deepEqual(["lightOn", "lightSlow", "lightOff"].map(key => en.t(key as "lightOn")), ["Online", "Slow", "Offline"]);
  assert.deepEqual(["lightOn", "lightSlow", "lightOff"].map(key => fa.t(key as "lightOn")), ["آنلاین", "کند", "آفلاین"]);
});

test("CLI-128 the light is at the icon's bottom right in both directions, with a colour for each state in both themes", () => {
  const css = readFileSync(new URL("../public/app.css", import.meta.url), "utf8");
  const tokens = readFileSync(new URL("../../ui/tokens.css", import.meta.url), "utf8");
  const rule = css.match(/\n\.light \{([^}]*)\}/)?.[1] ?? "";

  assert.match(rule, /position: absolute/);
  assert.match(rule, /(^|;)\s*right:/);
  assert.match(rule, /bottom:/);
  assert.doesNotMatch(rule, /inset-inline|left:/);
  for (const state of ["on", "slow", "off"]) {
    assert.match(css, new RegExp(`\\.light\\.${state} \\{ background: var\\(--light-${state}\\); \\}`));
    assert.match(tokens, new RegExp(`--light-${state}: light-dark\\(#[a-f0-9]+, #[a-f0-9]+\\)`));
  }
});
