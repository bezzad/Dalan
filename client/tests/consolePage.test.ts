// Rules: CLI-199, CLI-200, CLI-204, CLI-41, CLI-42, CLI-43, CLI-44
// The product page of Dalan Console (/console): its parts in order, its pictures, and words that say only what works today.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import type { PublicPage } from "../src/public.ts";

/** Just enough of the DOM to draw a public page in Node. */
class FakeElement {
  readonly tag: string;
  readonly attributes = new Map<string, string>();
  readonly children: (FakeElement | string)[] = [];
  readonly style = { setProperty: (name: string, value: string) => void this.attributes.set(`style ${name}`, value) };
  readonly classList = { add: (...names: string[]) => this.setAttribute("class", [this.className, ...names].join(" ").trim()) };
  constructor(tag: string) { this.tag = tag; }
  get className(): string { return this.attributes.get("class") ?? ""; }
  set className(value: string) { this.setAttribute("class", value); }
  set title(value: string) { this.setAttribute("title", value); }
  set type(value: string) { this.setAttribute("type", value); }
  get hidden(): boolean { return this.attributes.has("hidden"); }
  set hidden(value: boolean) { if (value) this.attributes.set("hidden", ""); else this.attributes.delete("hidden"); }
  set textContent(value: string) { this.children.splice(0, this.children.length, value); }
  get textContent(): string { return this.children.map(child => typeof child === "string" ? child : child.textContent).join(""); }
  setAttribute(name: string, value: string): void { this.attributes.set(name, value); }
  removeAttribute(name: string): void { this.attributes.delete(name); }
  getAttribute(name: string): string | null { return this.attributes.get(name) ?? null; }
  addEventListener(): void {}
  append(...nodes: (FakeElement | string)[]): void { this.children.push(...nodes); }
  prepend(...nodes: (FakeElement | string)[]): void { this.children.unshift(...nodes); }
  replaceChildren(...nodes: (FakeElement | string)[]): void { this.children.splice(0, this.children.length, ...nodes); }
  contains(): boolean { return false; }
}
Object.assign(globalThis, {
  document: { createElement: (tag: string) => new FakeElement(tag), createElementNS: (_: string, tag: string) => new FakeElement(tag),
    addEventListener() {}, removeEventListener() {}, getElementById: () => null },
});
globalThis.fetch = (async () => { throw new Error("no network in this test"); }) as typeof fetch;

const { publicScreen } = await import("../src/public.ts");
const { Language } = await import("../src/i18n.ts");
const { Consent } = await import("../src/consent.ts");

function storage() {
  const store = new Map<string, string>();
  return { getItem: (key: string) => store.get(key) ?? null, setItem: (key: string, value: string) => void store.set(key, value) };
}
const all = (root: FakeElement): FakeElement[] => [root, ...root.children.flatMap(child => typeof child === "string" ? [] : all(child))];
const byTag = (root: FakeElement, tag: string) => all(root).filter(element => element.tag === tag);
const hasClass = (element: FakeElement, name: string) => element.className.split(" ").includes(name);
const byClass = (root: FakeElement, name: string) => all(root).filter(element => hasClass(element, name));

const langs = ["fa", "en"] as const;
function content(lang: "fa" | "en"): FakeElement {
  const language = new Language({ lang: "", dir: "" }, storage());
  if (lang === "en") language.toggle();
  const page: string = "console";
  const screen = publicScreen(page as PublicPage, { language, loggedIn: false, email: null, user: null, go: () => {}, enter: () => {},
    tools: document.createElement("div"), consent: new Consent(storage()) }) as unknown as FakeElement;
  return byClass(screen, "content")[0]!;
}

type Shot = { name: string; device: string; width: number; height: number; en: string; fa: string };
const shots: Shot[] = JSON.parse(readFileSync(new URL("../public/console-shots/shots.json", import.meta.url), "utf8"));
/** The picture an <img> shows: its name, language and theme. */
const pictureOf = (image: FakeElement) => /^\/console-shots\/(.+)-(en|fa)-(light|dark)\.webp$/.exec(image.getAttribute("src") ?? "");

test("CLI-199 the page has its parts in order: hero, story, a real case, safety, the start, a closing call", () => {
  for (const lang of langs) {
    const sections = byTag(content(lang), "section").map(section => section.className.split(" ")[0]);
    assert.deepEqual(sections, ["hero", "story", "case", "security", "start", "cta"], lang);
  }
});

test("CLI-199 the hero has a title, one sentence and one primary call to the guide", () => {
  for (const lang of langs) {
    const hero = byClass(content(lang), "hero")[0];
    assert.ok(hero, `${lang}: a hero`);
    assert.equal(byTag(hero, "h2").length, 1);
    assert.equal(byTag(hero, "p").length, 1);
    const calls = [...byTag(hero, "a"), ...byTag(hero, "button")];
    assert.equal(calls.length, 1, `${lang}: one call`);
    assert.equal(calls[0]!.getAttribute("href"), "/guide/console");
    assert.ok(hasClass(calls[0]!, "primary"));
    assert.equal(calls[0]!.textContent, lang === "fa" ? "شروع کنید" : "Get started");
  }
});

test("CLI-204 the story tells the eight parts in the owner's order, each with a heading, a text and its own picture", () => {
  for (const lang of langs) {
    const steps = byClass(content(lang), "story-step");
    const pictures = steps.map(step => pictureOf(byTag(step, "img")[0]!)?.[1]);
    assert.deepEqual(pictures, ["threads", "models", "accounts", "projects", "new-project", "sessions", "terminal", "network"], lang);
    for (const step of steps) {
      assert.equal(byTag(step, "h3").length, 1);
      assert.ok(byTag(step, "p")[0]!.textContent.length > 40);
      assert.ok(byTag(step, "li").length >= 2 && byTag(step, "li").length <= 3);
    }
  }
});

test("CLI-199 the page ends with the button to the install guide", () => {
  for (const lang of langs) {
    const cta = byClass(content(lang), "cta")[0];
    assert.ok(cta, `${lang}: a closing call`);
    const call = byTag(cta, "a")[0]!;
    assert.equal(call.textContent, lang === "fa" ? "نصب کنسول" : "How to Install");
    assert.equal(call.getAttribute("href"), "/guide/console");
    assert.ok(hasClass(call, "primary"));
  }
});

test("CLI-199 the start has at most four short steps, and the real case is told in four", () => {
  for (const lang of langs) {
    const page = content(lang);
    const start = byClass(page, "start")[0];
    assert.ok(start, `${lang}: the start`);
    assert.ok(byTag(start, "li").length <= 4);
    const example = byClass(page, "case")[0]!;
    assert.match(example.textContent, lang === "fa" ? /روی کامپیوتر خودتان/ : /on your own computer/);
    assert.equal(byTag(example, "li").length, 4);
  }
});

test("CLI-199 every picture is lazy, has its size and alt text, and comes once per theme in the page's language", () => {
  for (const lang of langs) {
    const images = byTag(content(lang), "img");
    assert.ok(images.length >= 20, `${lang}: ${images.length} pictures`);
    const themes = new Map<string, string[]>();
    for (const image of images) {
      const [, name = "", shown = "", theme = ""] = pictureOf(image)!;
      const shot = shots.find(each => each.name === name)!;
      assert.equal(shown, lang);
      assert.equal(image.getAttribute("loading"), "lazy", name);
      assert.equal(image.getAttribute("width"), String(shot.width), name);
      assert.equal(image.getAttribute("height"), String(shot.height), name);
      assert.equal(image.getAttribute("alt"), shot[lang], name);
      // The style sheet hides the other theme's picture, and a hidden lazy picture is never downloaded.
      assert.ok(hasClass(image, `only-${theme}`), name);
      themes.set(name, [...(themes.get(name) ?? []), theme]);
    }
    for (const [name, found] of themes) assert.deepEqual(found.sort(), ["dark", "light"], `${lang} ${name}`);
  }
});

test("CLI-200 the words of the page promise only what works, and name the connection Secure Connection", () => {
  for (const lang of langs) {
    const text = content(lang).textContent;
    assert.match(text, lang === "fa" ? /اتصال امن/ : /Secure Connection/);
    assert.doesNotMatch(text, /VPN|remote desktop|full control|manage your computer|controls? your computer|always the best|وی‌پی‌ان|کنترل کامل|کنترل کامپیوتر|ریموت دسکتاپ|فیلترشکن/i);
    // CLI-41: English never names the country.
    if (lang === "en") assert.doesNotMatch(text, /iran|[\u0600-\u06ff]/i);
    // What a person connects is their own.
    const models = byClass(content(lang), "story-step")[1]!.textContent;
    assert.match(models, lang === "fa" ? /حساب‌های Claude و Codex خودتان/ : /your own Claude and Codex accounts/);
    assert.match(models, /Ollama/);
    // CON-19: the terminal is on from the start; what it asks for is a fresh passkey login.
    const terminal = byClass(content(lang), "story-step")[6]!.textContent;
    assert.match(terminal, lang === "fa" ? /کلید عبور/ : /passkey/);
    assert.doesNotMatch(terminal, /روشن می‌کنید|turn it on/);
  }
});

test("CLI-43 CLI-44 the page follows the glossary, and no heading or button ends with a full stop", () => {
  const fa = content("fa").textContent;
  assert.doesNotMatch(fa, /تازه|ویترین|پراکسی|پروکسی|ربات|ایجنت|ادمین|پلن|گفتگو|(?<![\u0600-\u06ff])(?:(?:اپ|لاگ)(?![\u0600-\u06ff])|می )/);
  for (const lang of langs) for (const tag of ["h2", "h3", "a"]) for (const element of byTag(content(lang), tag)) {
    assert.doesNotMatch(element.textContent, /[.۔]$/, element.textContent);
  }
});
