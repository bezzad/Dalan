// Rules: CLI-162, CLI-164, CLI-180, CLI-182, CLI-198, CLI-200, CLI-41, CLI-43, CLI-44, CLI-126, CON-38
// The console guide as a person sees it, drawn in Node: every step for a visitor, its pictures and what it needs and gives, the
// words that follow the system, help that quotes real messages, and commands with one definition.
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { test } from "node:test";
import type { PublicPage } from "../src/public.ts";

/** Just enough of the DOM to draw a public page in Node. */
class FakeElement {
  readonly tag: string;
  readonly attributes = new Map<string, string>();
  readonly children: (FakeElement | string)[] = [];
  readonly style = { setProperty() {} };
  readonly classList = { add: (...names: string[]) => this.setAttribute("class", [this.className, ...names].join(" ").trim()), toggle() {} };
  constructor(tag: string) { this.tag = tag; }
  get className(): string { return this.attributes.get("class") ?? ""; }
  set className(value: string) { this.setAttribute("class", value); }
  set title(value: string) { this.setAttribute("title", value); }
  get value(): string { return this.attributes.get("value") ?? ""; }
  set value(value: string) { this.setAttribute("value", value); }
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
  Element: FakeElement, HTMLElement: FakeElement,
  document: { createElement: (tag: string) => new FakeElement(tag), createElementNS: (_: string, tag: string) => new FakeElement(tag),
    addEventListener() {}, removeEventListener() {}, getElementById: () => null, activeElement: null },
});
const asked: string[] = [];
globalThis.fetch = (async (input: string | URL | Request) => {
  const path = String(input instanceof Request ? input.url : input);
  asked.push(path);
  if (!path.endsWith("/api/public/settings")) throw new Error(`a visitor's guide asked for ${path}`);
  return Response.json({ history_messages: 200, history_days: 30, access_log_days: 180, file_days: 30, update_expiry_seconds: 60,
    site_url: "https://dalanet.ir", sites_domain: "dalans.ir", bot_api_url: "https://api.dalanet.ir", contact_max_length: 2000 });
}) as typeof fetch;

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
type Lang = typeof langs[number];
const agents = {
  linux: "Mozilla/5.0 (X11; Linux x86_64)", macos: "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0)", windows: "Mozilla/5.0 (Windows NT 10.0; Win64; x64)",
};
/** The page for a visitor, or for `user`, as a browser of `system` draws it. */
async function draw(page: PublicPage, lang: Lang, system: keyof typeof agents = "linux", user: object | null = null): Promise<FakeElement> {
  Object.defineProperty(globalThis, "navigator", { value: { userAgent: agents[system] }, configurable: true });
  const language = new Language({ lang: "", dir: "" }, storage());
  if (lang === "en") language.toggle();
  const screen = publicScreen(page, { language, loggedIn: user !== null, email: null, user: user as never, go: () => {}, enter: () => {},
    tools: document.createElement("div"), consent: new Consent(storage()) }) as unknown as FakeElement;
  await new Promise(done => setTimeout(done, 5));
  return byClass(screen, "content")[0]!;
}
const guide = (lang: Lang, system: keyof typeof agents = "linux", user: object | null = null) => draw("guideConsole", lang, system, user);
const stepsOf = (page: FakeElement) => byClass(page, "flow-step");
const titleOf = (step: FakeElement) => byTag(step, "h3")[0]?.textContent ?? "";

const journey: [string, RegExp, RegExp][] = [
  ["the account", /دالان.*شوید|وارد/, /Log in/],
  ["the address", /آدرس/, /address/],
  ["the install", /نصب/, /Install Dalan/],
  ["the key", /حساب/, /account/],
  ["the setup", /کنسول/, /start the console/],
  ["the passkey", /کلید عبور/, /passkey/],
  ["the login", /باز کنید/, /Open the console/],
  ["AI accounts", /هوش مصنوعی/, /AI account/],
  ["Secure Connection", /اتصال امن/, /Secure Connection/],
  ["the phone", /گوشی/, /phone/],
  ["the first project", /پروژه/, /project/],
  ["the check", /بررسی|امتحان/, /Check/],
];

test("CLI-162 a visitor reads every step, from the account to the check, with no login wall", async () => {
  for (const lang of langs) {
    const page = await guide(lang);
    const titles = stepsOf(page).map(titleOf);
    assert.equal(titles.length, journey.length, `${lang}: ${titles.join(" | ") || "no steps, only a login card"}`);
    journey.forEach(([name, fa, en], i) => assert.match(titles[i]!, lang === "fa" ? fa : en, name));
    // Only what needs an account asks for the login: the first step and the key.
    const login = lang === "fa" ? "ورود" : "Log in";
    const withLogin = stepsOf(page).flatMap((step, i) => byTag(step, "button").some(button => button.textContent === login) ? [i] : []);
    assert.deepEqual(withLogin, [0, 3], lang);
    assert.equal(byClass(page, "waiting").length, 0, "no live box for a visitor");
  }
  assert.deepEqual([...new Set(asked)].map(path => path.replace(/^https?:\/\/[^/]+/, "")), ["/api/public/settings"]);
});

test("CLI-162 a user with no verified number sees every step and the button that verifies it", async () => {
  for (const lang of langs) {
    const page = await guide(lang, "linux", { name: "Sara", username: "sara", builder: "none", admin: false, has_phone: false });
    assert.equal(stepsOf(page).length, journey.length, lang);
    const verify = byTag(stepsOf(page)[0]!, "button").map(button => button.textContent);
    assert.deepEqual(verify, [lang === "fa" ? "تأیید شماره‌ی موبایل" : "Verify your mobile number"]);
    assert.doesNotMatch(page.textContent, /sara/i, "CLI-164: the user's name is nowhere");
  }
});

test("CLI-162 every step says what to expect, and what it needs stands above its action", async () => {
  for (const lang of langs) {
    const steps = stepsOf(await guide(lang));
    assert.equal(steps.length, journey.length, lang);
    for (const step of steps) assert.ok(byClass(step, "step-result").length >= 1, `${lang} ${titleOf(step)}: no expected result`);
    const needs = steps.filter(step => byClass(step, "step-needs").length === 1);
    assert.ok(needs.length >= 6, `${lang}: ${needs.length} steps with what they need`);
    for (const step of needs) {
      const parts = all(step);
      const action = parts.findIndex(part => hasClass(part, "command-line") || hasClass(part, "pill-line") || hasClass(part, "os-row"));
      if (action >= 0) assert.ok(parts.indexOf(byClass(step, "step-needs")[0]!) < action, titleOf(step));
    }
  }
});

test("CLI-162 CLI-180 the commands, each in its step, and one system picker in the whole guide", async () => {
  for (const lang of langs) for (const system of ["linux", "macos", "windows"] as const) {
    const page = await guide(lang, system);
    const steps = stepsOf(page);
    assert.equal(steps.length, journey.length, lang);
    const line = (i: number) => byTag(steps[i]!, "code").map(code => code.textContent.replace(/^[$>] /, ""));
    assert.ok(line(2).includes(system === "windows" ? "irm https://dalanet.ir/install.ps1 | iex" : "curl -fsSL https://dalanet.ir/install.sh | sh"), `${system}: ${line(2)}`);
    assert.ok(line(3).includes("dalan login <key>"), line(3).join());
    assert.ok(line(4).includes("dalan console setup --name console"), line(4).join());
    assert.ok(line(7).includes("claude setup-token"), line(7).join());
    assert.ok(line(9).includes("dalan passkey link"), line(9).join());
    assert.ok(line(11).includes("dalan status"), line(11).join());
    assert.deepEqual(steps.flatMap((step, i) => byClass(step, "os-row").length ? [i] : []), [2]);
    // The setup step has one command and says what it does by itself.
    assert.equal(byClass(steps[4]!, "command-line").length, 1);
    assert.match(steps[4]!.textContent, lang === "fa" ? /آدرس.*قفل/s : /address.*locks/s);
    assert.match(steps[1]!.textContent, /https:\/\/console\.dalans\.ir/);
  }
});

test("CLI-162 the setup, passkey and AI steps follow the system", async () => {
  const words = {
    fa: { sudo: /sudo/, admin: /Administrator/, pin: /Windows Hello|پین ویندوز/, press: /«نصب»/, page: /«صفحهٔ دانلود»/ },
    en: { sudo: /sudo/, admin: /Administrator/, pin: /Windows Hello|PIN for Windows/, press: /“Install”/, page: /“Download page”/ },
  };
  for (const lang of langs) {
    const w = words[lang];
    const text = async (system: "linux" | "windows") => stepsOf(await guide(lang, system)).map(step => step.textContent);
    const [linux, windows] = [await text("linux"), await text("windows")];
    assert.equal(linux.length, journey.length, lang);
    assert.match(linux[4]!, w.sudo);
    assert.doesNotMatch(linux[4]!, w.admin);
    assert.match(windows[4]!, w.admin);
    assert.doesNotMatch(windows[4]!, w.sudo);
    assert.match(windows[5]!, w.pin);
    assert.doesNotMatch(linux[5]!, w.pin);
    assert.match(linux[7]!, w.press);
    assert.doesNotMatch(linux[7]!, w.page);
    assert.match(windows[7]!, w.page);
    assert.doesNotMatch(windows[7]!, w.press);
  }
});

test("CLI-162 Secure Connection is optional and names Settings > Network; a new device goes over Settings > Devices (CLI-182)", async () => {
  for (const lang of langs) {
    const steps = stepsOf(await guide(lang));
    assert.equal(steps.length, journey.length, lang);
    assert.match(titleOf(steps[8]!), lang === "fa" ? /اختیاری/ : /optional/);
    assert.match(steps[8]!.textContent, lang === "fa" ? /فقط وقتی/ : /only when/);
    assert.match(steps[8]!.textContent, lang === "fa" ? /تنظیمات › شبکه/ : /Settings > Network/);
    assert.match(steps[9]!.textContent, lang === "fa" ? /تنظیمات › دستگاه‌ها.*«افزودن دستگاه»/s : /Settings > Devices.*“Add a device”/s);
  }
});

type Shot = { name: string; width: number; height: number; en: string; fa: string };
const shots: Shot[] = JSON.parse(readFileSync(new URL("../public/console-shots/shots.json", import.meta.url), "utf8"));
const pictures: Record<number, string[]> = {
  5: ["passkey-register"], 6: ["passkey-login"], 7: ["add-account", "ai-accounts"], 8: ["network"], 9: ["add-phone"], 10: ["new-project"], 11: ["chat", "terminal"],
};

test("CLI-162 CLI-198 the steps have their real pictures: lazy, with a size and an alt text, once per theme", async () => {
  for (const lang of langs) {
    const steps = stepsOf(await guide(lang));
    assert.equal(steps.length, journey.length, lang);
    steps.forEach((step, i) => {
      const images = byTag(step, "img");
      const names = (pictures[i] ?? []).flatMap(name => [`/console-shots/${name}-${lang}-light.webp`, `/console-shots/${name}-${lang}-dark.webp`]);
      assert.deepEqual(images.map(image => image.getAttribute("src")), names, `${lang} step ${i + 1}`);
      for (const image of images) {
        const shot = shots.find(each => image.getAttribute("src")!.startsWith(`/console-shots/${each.name}-${lang}-`))!;
        assert.equal(image.getAttribute("loading"), "lazy");
        assert.equal(image.getAttribute("alt"), shot[lang]);
        assert.deepEqual([image.getAttribute("width"), image.getAttribute("height")], [String(shot.width), String(shot.height)]);
      }
    });
  }
});

/** The source files under a folder of the repository, as one text. */
function sources(folder: string, files: RegExp): string {
  const root = new URL(`../../${folder}/`, import.meta.url);
  return readdirSync(root, { recursive: true, encoding: "utf8" }).filter(file => files.test(file) && !/(^|\/)(bin|obj)\//.test(file))
    .map(file => readFileSync(new URL(file, root), "utf8")).join("\n");
}

test("CLI-162 the help and the questions come after the steps, and a quoted message is really in the code", async () => {
  const code = `${sources("agent/Dalan.Agent", /\.(cs|js)$/)}\n${sources("src/Sites/Dalan.Sites", /\.(cs|js|json|sh|ps1)$/)}`.replaceAll('\\"', '"');
  for (const lang of langs) {
    const page = await guide(lang);
    const items = byClass(page, "help-item");
    assert.ok(items.length >= 15, `${lang}: ${items.length} entries of help and questions`);
    for (const item of items) {
      assert.equal(item.tag, "details");
      assert.ok(byTag(item, "summary")[0]!.textContent.length > 8);
      assert.ok(byTag(item, "p").some(text => text.textContent.length > 30), byTag(item, "summary")[0]!.textContent);
    }
    const quotes = byClass(page, "help-message").map(quote => quote.textContent);
    assert.ok(quotes.length >= 8, `${lang}: ${quotes.length} quoted messages`);
    for (const quote of quotes) assert.ok(code.includes(quote), `${lang}: no program prints: ${quote}`);
  }
});

test("CLI-200 CLI-41 CLI-43 CLI-44 CLI-126 CON-38 the words of the guide", async () => {
  for (const lang of langs) for (const system of ["linux", "windows"] as const) {
    const page = await guide(lang, system);
    assert.equal(stepsOf(page).length, journey.length, lang);
    const text = page.textContent;
    assert.doesNotMatch(text, /VPN|remote desktop|full control|وی‌پی‌ان|فیلترشکن|کنترل کامل|ریموت دسکتاپ|claude[ -]?code/i);
    assert.doesNotMatch(text, /long polling|getUpdates|\brelay\b|\btunnel\b|public IP|\bproxy\b|\bagent\b|subdomain/i);
    if (lang === "en") assert.doesNotMatch(text, /iran|[\u0600-\u06ff]/i);
    else assert.doesNotMatch(text, /تازه|ویترین|ربات|ایجنت|ادمین|پلن|گفتگو|پروکسی|(?<![\u0600-\u06ff])(?:(?:اپ|لاگ)(?![\u0600-\u06ff])|می )/);
    // A summary may quote a message with its full stop; the title of the entry is the <strong>.
    for (const tag of ["h2", "h3", "h4", "button", "strong"]) for (const element of byTag(page, tag)) {
      assert.doesNotMatch(element.textContent, /[.۔]$/, element.textContent);
    }
  }
});

test("CLI-162 a command of the dalan program has one definition, and /llms.txt has the same ones", () => {
  const src = new URL("../src/", import.meta.url);
  const written = readdirSync(src, { recursive: true, encoding: "utf8" }).filter(file => file.endsWith(".ts") && file !== "appGuide.ts")
    // A message quoted from a program is no command of ours; the test above holds it to that program's code.
    .flatMap(file => (readFileSync(new URL(file, src), "utf8").replace(/quote: "[^"\n]*"/g, "").match(/["'`][^"'`\n]*dalan (?:login [$<"]|console setup|passkey link|status)/g) ?? []).map(found => `${file}: ${found}`));
  assert.deepEqual(written, [], "write it once, in appGuide.ts");
  const llms = readFileSync(new URL("../../src/Admin/Dalan.Admin/PublicPages/llms.txt", import.meta.url), "utf8");
  for (const command of ["curl -fsSL {site}/install.sh | sh", "irm {site}/install.ps1 | iex", "dalan login <", "dalan console setup --name <name>", "dalan status", "dalan passkey link", "claude setup-token"]) {
    assert.ok(llms.includes(command), command);
  }
});

test("CLI-180 the guide page has three equal cards: bots, sites and the console", async () => {
  for (const lang of langs) {
    const page = await draw("guide", lang);
    const cards = byTag(byClass(page, "choices")[0]!, "article");
    assert.deepEqual(cards.map(card => byTag(card, "a").map(link => link.getAttribute("href"))), [["/guide/bot"], ["/guide/site"], ["/guide/console"]]);
    for (const card of cards) {
      assert.equal(byClass(card, "card-head").length, 1);
      assert.ok(hasClass(byTag(card, "a")[0]!, "primary"));
    }
  }
});
