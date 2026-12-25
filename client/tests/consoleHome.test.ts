// Rules: CLI-26, CLI-107, CLI-109, CLI-126, CLI-136, CLI-200, CLI-201, CLI-202, CLI-205, CLI-41, CLI-44
// Dalan Console as the third product: on the home page and in the showcase, with its pictures and one button.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import type { PublicPage } from "../src/public.ts";

/** Just enough of the DOM to draw a public page in Node and press its buttons. */
class FakeElement {
  readonly tag: string;
  readonly attributes = new Map<string, string>();
  readonly children: (FakeElement | string)[] = [];
  readonly listeners = new Map<string, (event?: unknown) => void>();
  readonly style = { setProperty: (name: string, value: string) => void this.attributes.set(`style ${name}`, value) };
  readonly classList = { add: (...names: string[]) => this.setAttribute("class", [this.className, ...names].join(" ").trim()) };
  constructor(tag: string) { this.tag = tag; }
  get className(): string { return this.attributes.get("class") ?? ""; }
  set className(value: string) { this.setAttribute("class", value); }
  set title(value: string) { this.setAttribute("title", value); }
  set type(value: string) { this.setAttribute("type", value); }
  get hidden(): boolean { return this.attributes.has("hidden"); }
  set hidden(value: boolean) { if (value) this.attributes.set("hidden", ""); else this.attributes.delete("hidden"); }
  get disabled(): boolean { return this.attributes.has("disabled"); }
  set disabled(value: boolean) { if (value) this.attributes.set("disabled", ""); else this.attributes.delete("disabled"); }
  set textContent(value: string) { this.children.splice(0, this.children.length, value); }
  get textContent(): string { return this.children.map(child => typeof child === "string" ? child : child.textContent).join(""); }
  setAttribute(name: string, value: string): void { this.attributes.set(name, value); }
  getAttribute(name: string): string | null { return this.attributes.get(name) ?? null; }
  removeAttribute(name: string): void { this.attributes.delete(name); }
  addEventListener(name: string, listener: (event?: unknown) => void): void { this.listeners.set(name, listener); }
  append(...nodes: (FakeElement | string)[]): void { this.children.push(...nodes); }
  prepend(...nodes: (FakeElement | string)[]): void { this.children.unshift(...nodes); }
  replaceChildren(...nodes: (FakeElement | string)[]): void { this.children.splice(0, this.children.length, ...nodes); }
  contains(): boolean { return false; }
  focus(): void {}
  scrollIntoView(): void { scrolled.push(this.getAttribute("id") ?? ""); }
}
const scrolled: string[] = [];
let shown: FakeElement | null = null;
Object.assign(globalThis, {
  document: {
    createElement: (tag: string) => new FakeElement(tag), createElementNS: (_: string, tag: string) => new FakeElement(tag),
    addEventListener() {}, removeEventListener() {},
    getElementById: (id: string) => shown ? all(shown).find(element => element.getAttribute("id") === id) ?? null : null,
  },
});
globalThis.fetch = (async () => { throw new Error("no network in this test"); }) as typeof fetch;

const { publicScreen } = await import("../src/public.ts");
const { Language } = await import("../src/i18n.ts");
const { Consent } = await import("../src/consent.ts");
const pages = await import("../src/pages.ts");
const { heads } = await import("../src/heads.ts");

function storage() {
  const store = new Map<string, string>();
  return { getItem: (key: string) => store.get(key) ?? null, setItem: (key: string, value: string) => void store.set(key, value) };
}
function all(root: FakeElement): FakeElement[] {
  return [root, ...root.children.flatMap(child => typeof child === "string" ? [] : all(child))];
}
const byTag = (root: FakeElement, tag: string) => all(root).filter(element => element.tag === tag);
const hasClass = (element: FakeElement, name: string) => element.className.split(" ").includes(name);
const byClass = (root: FakeElement, name: string) => all(root).filter(element => hasClass(element, name));

const langs = ["fa", "en"] as const;
type Lang = typeof langs[number];
function content(page: "landing" | "showcase", lang: Lang): FakeElement {
  const language = new Language({ lang: "", dir: "" }, storage());
  if (lang === "en") language.toggle();
  const name: string = page;
  const screen = publicScreen(name as PublicPage, { language, loggedIn: false, email: null, user: null, go: () => {}, enter: () => {},
    tools: document.createElement("div"), consent: new Consent(storage()) }) as unknown as FakeElement;
  shown = screen;
  return byClass(screen, "content")[0]!;
}
const sections = (root: FakeElement) => root.children.filter((child): child is FakeElement => typeof child !== "string" && child.tag === "section");
const byId = (root: FakeElement, id: string) => all(root).find(element => element.getAttribute("id") === id);
const picturesOf = (root: FakeElement) => byTag(root, "img")
  .map(image => /^\/console-shots\/(.+)-(en|fa)-(light|dark)\.webp$/.exec(image.getAttribute("src") ?? "")).filter(found => found !== null);
const press = (element: FakeElement) => element.listeners.get("click")!({ preventDefault() {}, stopPropagation() {} });

test("CLI-26 CLI-109 only bots and sites have a card with a traffic picture on the home page", () => {
  for (const lang of langs) {
    const plans = byId(content("landing", lang), "plans")!;
    const cards = byClass(plans, "product");
    assert.deepEqual(cards.map(card => byTag(card, "a").map(link => link.getAttribute("href"))), [["/guide/bot"], ["/guide/site"]], lang);
    for (const card of cards) assert.equal(byClass(card, "traffic").length, 1, `${lang}: every card has its picture`);
    assert.equal(byClass(plans, "traffic").length, 2, lang);
  }
});

test("CLI-107 CLI-26 each card has a picture of its own, with no written points and one text alternative", () => {
  const spoken: string[] = [];
  for (const lang of langs) {
    const figures = byClass(byId(content("landing", lang), "plans")!, "traffic");
    for (const figure of figures) assert.deepEqual(byTag(figure, "li").map(item => item.textContent), [], `${lang}: no written points`);
    // The bot picture has no words; the site picture only its address (the domain comes with the settings).
    assert.deepEqual(figures.map(figure => figure.textContent), ["", "mysite"], lang);
    const pictures = figures.map(figure => all(figure).filter(element => element.getAttribute("role") === "img"));
    assert.deepEqual(pictures.map(found => found.length), [1, 1], `${lang}: one picture, one text alternative`);
    const names = pictures.map(found => found[0]!.getAttribute("aria-label") ?? "");
    for (const name of names) assert.match(name, lang === "fa" ? /دالان.*کامپیوتر خانه/ : /Dalan.*home computer/);
    spoken.push(...names);
    const shapes = (root: FakeElement) => all(root).map(element => element.getAttribute("d")).join();
    assert.notEqual(shapes(figures[0]!), shapes(figures[1]!), `${lang}: two different pictures`);
  }
  assert.equal(new Set(spoken).size, 4);
});

test("CLI-136 CLI-126 the hero, the closing call and the page's descriptions name bots and sites, not the console", () => {
  assert.equal(pages.hero.fa.title, "بات و سایت شما،");
  assert.equal(pages.hero.en.title, "Your bot and site,");
  assert.equal(pages.labels.fa.plansTitle, "چه چیزی را می‌خواهید آنلاین کنید؟");
  assert.equal(pages.labels.en.plansTitle, "What do you want to put online?");
  assert.equal(heads["/"]!.fa.title, "دالان | بات و سایت روی کامپیوتر خودتان");
  assert.equal(heads["/"]!.en.title, "Dalan | Bots and sites on your own computer");
  for (const lang of langs) assert.doesNotMatch(JSON.stringify([pages.hero[lang], pages.closing[lang], heads["/"]]), /کنسول|console/i, lang);
  assert.match(heads["/"]!.fa.description, /بات یا سایت/);
  const manifest = JSON.parse(readFileSync(new URL("../public/manifest.webmanifest", import.meta.url), "utf8")) as { description: string };
  assert.equal(manifest.description, heads["/"]!.fa.description);
  assert.ok(readFileSync(new URL("../public/index.html", import.meta.url), "utf8").includes(`content="${heads["/"]!.fa.description}"`));
});

test("CLI-201 the console is the third product: one part at the end of the products section, three points at most, one picture, one button", () => {
  for (const lang of langs) {
    const page = content("landing", lang);
    const part = byId(page, "plans")!.children.at(-1) as FakeElement;
    assert.ok(hasClass(part, "console-part"), `${lang}: ${part.className}`);
    assert.equal(byClass(page, "console-part").length, 1);
    assert.equal(byTag(page, "a").filter(link => link.getAttribute("href") === "/console").length, 1, `${lang}: explained once`);
    assert.equal(byTag(part, "h2").length, 1);
    assert.ok(byTag(part, "li").length >= 1 && byTag(part, "li").length <= 3);
    const calls = [...byTag(part, "a"), ...byTag(part, "button")];
    assert.equal(calls.length, 1);
    assert.equal(calls[0]!.getAttribute("href"), "/console");
    const found = picturesOf(part);
    assert.deepEqual(found.map(picture => [picture[2], picture[3]]), [[lang, "light"], [lang, "dark"]]);
    for (const image of byTag(part, "img")) assert.equal(image.getAttribute("loading"), "lazy");
  }
});

test("CLI-202 the showcase ends with Dalan's own product, apart from the customers' work", () => {
  for (const lang of langs) {
    const page = content("showcase", lang);
    const part = sections(page).at(-1)!;
    assert.ok(hasClass(part, "from-dalan"), lang);
    assert.equal(byTag(part, "h2")[0]!.textContent, lang === "fa" ? "از خود دالان" : "From Dalan");
    assert.equal(byClass(part, "card").length, 0, "not a customer's card");
    assert.deepEqual([...new Set(picturesOf(part).map(picture => picture[1]))], ["desktop-threads", "threads"]);
    const links = byTag(part, "a");
    assert.deepEqual(links.map(link => [link.textContent, link.getAttribute("href")]),
      [[lang === "fa" ? "اطلاعات بیشتر" : "More information", "/guide/console"]]);
    assert.equal(links[0]!.getAttribute("target"), null, "it stays on the site");
    // A button under the page's title jumps to it, so it is not lost under the customers' work.
    const jump = byTag(page, "button").find(button => hasClass(button, "jump"))!;
    assert.ok(jump, `${lang}: a button to the part`);
    scrolled.length = 0;
    press(jump);
    assert.deepEqual(scrolled, [part.getAttribute("id")]);
  }
});

test("CLI-202 CLI-205 the console part has no demo: its button is the only control, right after the pictures", () => {
  for (const lang of langs) {
    const part = sections(content("showcase", lang)).at(-1)!;
    assert.deepEqual(byTag(part, "button").map(button => button.textContent), [], lang);
    assert.deepEqual(part.children.map(child => typeof child === "string" ? child : child.tag), ["h2", "h3", "p", "div", "div"], lang);
    assert.ok(hasClass(part.children[3] as FakeElement, "device-pair"), lang);
    assert.doesNotMatch(part.textContent, /نمایشی|خودتان امتحان|demo|try it yourself/i);
  }
});

test("CLI-200 the words of the home page and the showcase promise only what works", () => {
  for (const lang of langs) for (const page of ["landing", "showcase"] as const) {
    const root = content(page, lang);
    assert.doesNotMatch(root.textContent, /VPN|remote desktop|full control|manage your computer|controls? your computer|always the best|وی‌پی‌ان|کنترل کامل|کنترل کامپیوتر|ریموت دسکتاپ|فیلترشکن/i, `${page} ${lang}`);
    if (lang === "en") assert.doesNotMatch(root.textContent, /iran|[\u0600-\u06ff]/i, page);
    else assert.doesNotMatch(root.textContent, /ویترین|تازه/);  // CLI-43: «جدید», not «تازه»
  }
});

test("CLI-44 no heading or button of the new parts ends with a full stop", () => {
  for (const lang of langs) for (const page of ["landing", "showcase"] as const) {
    const root = content(page, lang);
    for (const tag of ["h2", "h3", "a", "button"]) for (const element of byTag(root, tag)) {
      assert.doesNotMatch(element.textContent, /[.۔]$/, element.textContent);
    }
  }
});
