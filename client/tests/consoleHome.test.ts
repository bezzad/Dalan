// Rules: CLI-26, CLI-107, CLI-109, CLI-126, CLI-136, CLI-200, CLI-201, CLI-202, CLI-205, CLI-41, CLI-44
// Dalan Console as the third product: on the home page and in the showcase, with the preview a visitor can operate.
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
let asked = 0;
globalThis.fetch = (async () => { asked++; throw new Error("no network in this test"); }) as typeof fetch;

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
/** What the person can see: nothing under a hidden element. */
function visible(root: FakeElement): FakeElement[] {
  return root.hidden ? [] : [root, ...root.children.flatMap(child => typeof child === "string" ? [] : visible(child))];
}
const seenText = (root: FakeElement): string => root.hidden ? "" : root.children.map(child => typeof child === "string" ? child : seenText(child)).join("");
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
    assert.equal(links.length, 1);
    assert.equal(links[0]!.getAttribute("href"), "/console");
    assert.equal(links[0]!.getAttribute("target"), null, "it stays on the site");
    // A button under the page's title jumps to it, so it is not lost under the customers' work.
    const jump = byTag(page, "button").find(button => hasClass(button, "jump"))!;
    assert.ok(jump, `${lang}: a button to the part`);
    scrolled.length = 0;
    press(jump);
    assert.deepEqual(scrolled, [part.getAttribute("id")]);
  }
});

const words = {
  fa: { demo: /نمایشی/, send: "ارسال درخواست", next: "گام بعد", reset: "از اول", stop: "توقف", resume: "ادامه",
    working: "در حال کار", blocked: "منتظر پیش‌نیاز", done: "تمام شد", stopped: "متوقف شد", personal: "شخصی", team: "تیم",
    goesOn: /این سشن با شخصی ادامه می‌دهد/, carried: /به‌صورت متن/, routing: "مسیریابی تسک" },
  en: { demo: /demo/i, send: "Send the request", next: "Next step", reset: "Start over", stop: "Stop", resume: "Continue",
    working: "Working", blocked: "Blocked", done: "Done", stopped: "Stopped", personal: "Personal", team: "Team",
    goesOn: /This session goes on with Personal/, carried: /went as text/, routing: "Task routing" },
} as const;

function demoOf(lang: Lang) {
  const demo = byClass(content("showcase", lang), "console-demo")[0]!;
  assert.ok(demo, `${lang}: a preview`);
  const button = (name: string) => visible(demo).find(element => element.tag === "button" && element.textContent === name && !element.disabled);
  const click = (name: string) => {
    const found = button(name);
    assert.ok(found, `${lang}: the button "${name}"`);
    press(found);
  };
  const refs = () => visible(demo).filter(element => hasClass(element, "console-ref"));
  const states = () => refs().map(ref => byClass(ref, "console-state")[0]!.textContent);
  return { demo, button, click, refs, states, w: words[lang] };
}

test("CLI-205 the preview says it is a demo, and one request becomes four threads, three at work and one waiting", () => {
  for (const lang of langs) {
    const { demo, click, button, refs, states, w } = demoOf(lang);
    assert.match(seenText(demo), w.demo);
    assert.equal(refs().length, 0, "nothing runs before the request is sent");
    click(w.send);
    assert.equal(button(w.send), undefined);
    assert.deepEqual(states(), [w.working, w.working, w.working, w.blocked]);
  }
});

test("CLI-205 the threads move step by step; the waiting one starts after the others, and the results come back", () => {
  for (const lang of langs) {
    const { demo, click, button, states, w } = demoOf(lang);
    click(w.send);
    click(w.next);
    click(w.next);
    assert.deepEqual(states(), [w.working, w.working, w.done, w.blocked]);
    click(w.next);
    click(w.next);
    assert.deepEqual(states(), [w.done, w.done, w.done, w.working]);
    click(w.next);
    click(w.next);
    assert.deepEqual(states(), [w.done, w.done, w.done, w.done]);
    assert.equal(button(w.next), undefined);
    assert.ok(visible(demo).some(element => hasClass(element, "console-result")), "the results are back in the chat");
    click(w.reset);
    assert.deepEqual(states(), []);
    assert.ok(button(w.send));
  }
});

test("CLI-205 a thread shows its model and why, and can be stopped and continued", () => {
  for (const lang of langs) {
    const { demo, click, button, refs, states, w } = demoOf(lang);
    click(w.send);
    press(refs()[1]!);
    const detail = () => seenText(byClass(demo, "console-thread")[0]!);
    assert.match(detail(), /GPT-5\.6-sol/);
    assert.ok(detail().includes(w.routing), lang);
    press(refs()[0]!);
    assert.match(detail(), /Opus 5\.6/);
    click(w.stop);
    assert.equal(states()[0], w.stopped);
    click(w.next);
    click(w.next);
    click(w.next);
    assert.equal(button(w.next), undefined, "only the stopped thread is left, and it does not move on its own");
    assert.equal(states()[0], w.stopped, "a stopped thread does not move");
    assert.equal(states()[3], w.blocked);
    click(w.resume);
    assert.equal(states()[0], w.working);
  }
});

test("CLI-205 the account of the chat can be switched", () => {
  for (const lang of langs) {
    const { demo, w } = demoOf(lang);
    const account = byClass(demo, "console-account")[0]!;
    const options = () => visible(demo).filter(element => hasClass(element, "console-account-option"));
    assert.equal(account.getAttribute("aria-expanded"), "false");
    assert.equal(options().length, 0);
    press(account);
    assert.equal(account.getAttribute("aria-expanded"), "true");
    assert.equal(options().length, 4, "two Claude accounts, one Codex account and one local model");
    press(options().find(option => option.textContent.includes(w.personal))!);
    assert.equal(account.getAttribute("aria-expanded"), "false");
    assert.ok(account.textContent.includes(w.personal));
    assert.match(seenText(demo), w.goesOn);
    press(account);
    press(options().find(option => option.textContent.includes(w.team))!);
    assert.match(seenText(demo), w.carried);
  }
});

test("CLI-205 a screen reader hears the states of the threads in the page's own language", () => {
  for (const lang of langs) {
    const { demo, click, w } = demoOf(lang);
    click(w.send);
    click(w.next);
    const status = all(demo).find(element => element.getAttribute("role") === "status")!;
    assert.equal(status.textContent.split(lang === "fa" ? "، " : ", ").length, 4, `${lang}: ${status.textContent}`);
  }
});

test("CLI-205 the preview asks the server for nothing", () => {
  const { demo, click, w } = demoOf("en");
  const before = asked;
  click(w.send);
  click(w.next);
  press(byClass(demo, "console-account")[0]!);
  assert.equal(asked, before);
  assert.equal(byTag(demo, "input").length + byTag(demo, "a").length + byTag(demo, "img").length, 0);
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
