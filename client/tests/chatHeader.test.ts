// Rules: CLI-45, CLI-91, CLI-115, CLI-128, CLI-151, CLI-153, CLI-224, CLI-225
// The chat page is the bot's own page: its icon and name, then search, the bell, the user menu and the Dalan mark.
// A press on the icon or the name opens the bot's details.
import assert from "node:assert/strict";
import { test } from "node:test";
import type { Message } from "../src/messages.ts";

/** Just enough of the DOM for the chat header, run in Node. */
class FakeElement {
  readonly tag: string;
  readonly attributes = new Map<string, string>();
  readonly children: (FakeElement | string)[] = [];
  readonly listeners = new Map<string, (event?: unknown) => void>();
  value = "";
  readonly classList = {
    add: (name: string) => this.setAttribute("class", `${this.className} ${name}`.trim()),
    toggle: (name: string, on: boolean) => this.setAttribute("class",
      [...this.className.split(" ").filter(each => each && each !== name), ...(on ? [name] : [])].join(" ")),
  };
  constructor(tag: string) { this.tag = tag; }
  get className(): string { return this.attributes.get("class") ?? ""; }
  get hidden(): boolean { return this.attributes.has("hidden"); }
  set hidden(value: boolean) { if (value) this.attributes.set("hidden", ""); else this.attributes.delete("hidden"); }
  get disabled(): boolean { return this.attributes.has("disabled"); }
  set disabled(value: boolean) { if (value) this.attributes.set("disabled", ""); else this.attributes.delete("disabled"); }
  set textContent(value: string) { this.children.splice(0, this.children.length, value); }
  get textContent(): string { return this.children.map(child => typeof child === "string" ? child : child.textContent).join(""); }
  setAttribute(name: string, value: string): void { this.attributes.set(name, value); }
  getAttribute(name: string): string | null { return this.attributes.get(name) ?? null; }
  addEventListener(name: string, listener: (event?: unknown) => void): void { this.listeners.set(name, listener); }
  append(...nodes: (FakeElement | string)[]): void { this.children.push(...nodes); }
  replaceChildren(...nodes: (FakeElement | string)[]): void { this.children.splice(0, this.children.length, ...nodes); }
  focus(): void {}
}
const all = (root: FakeElement): FakeElement[] => root.children.flatMap(child => typeof child === "string" ? [] : [child, ...all(child)]);
Object.assign(globalThis, {
  document: {
    createElement: (tag: string) => new FakeElement(tag),
    createElementNS: (_: string, tag: string) => new FakeElement(tag),
  },
});

const { botInfo, botLink, chatHeader, consoleAddress, consoleLink, matchingMessages, offlineBar } = await import("../src/chatHeader.ts");

const t = (key: "search" | "close" | "botInfo" | "console" | "lightOn" | "lightSlow" | "lightOff") =>
  ({ search: "Search", close: "Close", botInfo: "Bot details", console: "Console", lightOn: "Online", lightSlow: "Slow", lightOff: "Offline" })[key];
const tool = (name: string) => { const element = new FakeElement("button"); element.setAttribute("class", name); return element as unknown as HTMLElement; };

test("CLI-45 the chat header shows only the bot's icon and name, then search, the bell, the user menu and the Dalan mark", () => {
  const header = chatHeader({ username: "mofid", t, onSearch: () => {}, onInfo: () => {}, tools: [tool("menu bell"), tool("menu user"), tool("home")] });
  header.showBot("Arcane", null);
  header.status.textContent = "online";
  const element = header.element as unknown as FakeElement;
  const text = element.textContent;

  assert.equal(text, "AArcane");
  assert.doesNotMatch(text, /@mofid|online/);
  const buttons = all(element).filter(child => child.tag === "button").map(child => child.className);
  assert.deepEqual(buttons.filter(name => name !== "round close"), ["bot-info", "round search", "menu bell", "round console", "menu user", "home"]);
  assert.ok(!all(element).some(child => child.className.includes("theme")), "no theme button");
  assert.doesNotMatch(text, /Back|بازگشت/);
  assert.ok(!all(element).some(child => child.className.includes("lang")), "no language button");
});

test("CLI-115 a press on the bot's icon or name opens its details", () => {
  let opened = 0;
  const header = chatHeader({ username: "mofid", t, onSearch: () => {}, onInfo: () => { opened++; }, tools: [] });
  const who = all(header.element as unknown as FakeElement).find(child => child.className === "bot-info")!;
  assert.ok(all(who).some(child => child.className.split(" ").includes("face")), "the icon is in the button");
  assert.equal(who.getAttribute("title"), "Bot details");

  who.listeners.get("click")!();

  assert.equal(opened, 1);
});

test("CLI-151 the action shows under the name with three dots, and goes away", () => {
  const header = chatHeader({ username: "mofid", t, onSearch: () => {}, onInfo: () => {}, tools: [] });
  const action = all(header.element as unknown as FakeElement).find(child => child.className === "action")!;
  assert.ok(action.hidden, "hidden at first");

  header.showAction("typing");

  assert.ok(!action.hidden);
  assert.equal(action.textContent, "typing");
  const dots = all(action).find(child => child.className === "dots")!;
  assert.equal(dots.children.length, 3);

  header.showAction(null);

  assert.ok(action.hidden);
});

const infoText = (key: string) => ({ botInfo: "Bot details", close: "Close", copy: "Copy", copied: "Copied.", share: "Share", botLink: "Bot link", botQr: "QR code",
  clearMessages: "Clear all chat messages" })[key]!;

const nothing = { ready: false, ask: async () => null, run: async () => null };

test("CLI-115 the details show the icon, name, @username, status, the QR and the link with Copy and Share", async () => {
  const copied: string[] = [];
  const shared: { title: string; url: string }[] = [];
  const toasts: string[] = [];
  const dialog = botInfo({
    t: infoText, name: "Mofid", username: "mofidbot", iconUrl: null, status: "online",
    link: botLink("https://dalanet.ir", "mofidbot"), qrUrl: "/api/bots/4/qr",
    copy: async text => { copied.push(text); }, share: async data => { shared.push(data); }, toast: text => toasts.push(text), clear: nothing,
  }) as unknown as FakeElement;
  const text = dialog.textContent;

  assert.equal(dialog.tag, "dialog");
  assert.ok(["M", "Mofid", "@mofidbot", "online", "https://dalanet.ir/@mofidbot"].every(part => text.includes(part)), text);
  assert.equal(all(dialog).find(child => child.className === "qr")!.getAttribute("src"), "/api/bots/4/qr");
  const button = (words: string) => all(dialog).find(child => child.tag === "button" && child.textContent.includes(words))!;
  button("Copy").listeners.get("click")!();
  button("Share").listeners.get("click")!();
  await new Promise(resolve => setTimeout(resolve, 0));

  assert.deepEqual(copied, ["https://dalanet.ir/@mofidbot"]);
  assert.deepEqual(toasts, ["Copied."]);
  assert.deepEqual(shared, [{ title: "Mofid", url: "https://dalanet.ir/@mofidbot" }]);
});

test("CLI-115 with no share sheet on the device there is no Share button", () => {
  const dialog = botInfo({
    t: infoText, name: "Mofid", username: "mofidbot", iconUrl: null, status: "", link: "https://dalanet.ir/@mofidbot",
    qrUrl: "/api/bots/4/qr", copy: async () => {}, share: null, toast: () => {}, clear: nothing,
  }) as unknown as FakeElement;

  assert.ok(!dialog.textContent.includes("Share"));
  assert.ok(!dialog.textContent.includes(" · "), "no dot without a status");
});

/** The details with a "Clear all chat messages" button that answers what the test gives. */
function detailsToClear(clear: { ready: boolean; ask: () => Promise<number | null>; run: (upTo: number) => Promise<string | null> }) {
  const dialog = botInfo({
    t: infoText, name: "Mofid", username: "mofidbot", iconUrl: null, status: "online", link: "https://dalanet.ir/@mofidbot",
    qrUrl: "/api/bots/4/qr", copy: async () => {}, share: async () => {}, toast: () => {}, clear,
  }) as unknown as FakeElement & { close: () => void };
  const state = { closed: false };
  dialog.close = () => { state.closed = true; };
  const buttons = all(dialog).filter(child => child.tag === "button");
  return { dialog, state, buttons, button: buttons.find(child => child.textContent === "Clear all chat messages") };
}
const settled = () => new Promise(resolve => setTimeout(resolve, 0));

test("CLI-225 the details end with a red Clear all chat messages, off when there is nothing to clear", () => {
  const { buttons, button } = detailsToClear({ ready: false, ask: async () => null, run: async () => null });
  assert.ok(button, "the button is there");
  assert.equal(buttons.at(-1), button, "after the link and Share");
  assert.match(button.className, /\bdanger\b/);
  assert.ok(button.disabled);
});

test("CLI-225 it asks first, sends the newest id once, and closes the details only when the messages are gone", async () => {
  const sent: number[] = [];
  let answer: number | null = null;
  let failure: string | null = "Failed.";
  let finish = () => {};
  const { dialog, state, button } = detailsToClear({
    ready: true, ask: async () => answer,
    run: upTo => { sent.push(upTo); return new Promise(resolve => { finish = () => resolve(failure); }); },
  });
  assert.ok(button, "the button is there");
  const press = async () => { button.listeners.get("click")!(); await settled(); };

  await press();
  assert.deepEqual(sent, [], "Cancel sends nothing");
  assert.ok(!button.disabled);

  answer = 41;
  await press();
  assert.deepEqual(sent, [41]);
  assert.ok(button.disabled, "off while it runs");
  assert.equal(button.getAttribute("aria-busy"), "true");
  finish();
  await settled();
  assert.ok(!state.closed);
  assert.ok(!button.disabled, "a failure can be tried again");
  assert.equal(button.getAttribute("aria-busy"), "false");
  assert.equal(all(dialog).find(child => child.getAttribute("role") === "alert")?.textContent, "Failed.");

  failure = null;
  await press();
  finish();
  await settled();
  assert.ok(state.closed);
});

test("CLI-224 CLI-225 the questions say who loses the messages, that there is no way back, and what Dalan cannot delete", async () => {
  const { texts } = await import("../src/i18n.ts");
  const en = texts.en as Record<string, string>, fa = texts.fa as Record<string, string>;
  assert.equal(en["clearMessages"], "Clear all chat messages");
  assert.equal(fa["clearMessages"], "پاک‌کردن همه‌ی پیام‌ها");
  for (const key of ["deleteMessageConfirm", "clearMessagesConfirm"]) {
    assert.match(en[key] ?? "", /for you and the bot\?.*cannot be undone.*may have its own copy/, key);
    assert.match(fa[key] ?? "", /برای شما و بات|گفت‌وگوی شما و بات/, key);
    assert.match(fa[key] ?? "", /برگشت ندارد.*شاید.*نسخه‌ای نزد خودش/, key);
  }
  assert.match(en["clearMessagesConfirm"]!, /\{name\}.*The chat .* stay/);
});

test("CLI-45 search opens a box, sends the words, and Escape closes it with an empty search", () => {
  const words: string[] = [];
  const header = chatHeader({ username: "mofid", t, onSearch: query => words.push(query), onInfo: () => {}, tools: [] });
  const element = header.element as unknown as FakeElement;
  const box = all(element).find(child => child.className === "search")!;
  const input = all(box).find(child => child.tag === "input")!;
  assert.ok(box.hidden);

  all(element).find(child => child.className === "round search")!.listeners.get("click")!();
  assert.ok(!box.hidden);
  input.value = "clock";
  input.listeners.get("input")!();
  input.listeners.get("keydown")!({ key: "Escape" });

  assert.ok(box.hidden);
  assert.deepEqual(words, ["clock", ""]);
});

test("CLI-45 search keeps only the messages whose text or file name has the words", () => {
  const message = (id: number, text: string, file?: string): Message => ({ id, version: id, from: "bot", text, date: "2026-11-23T10:00:00Z",
    ...(file ? { file: { id: "f", kind: "photo" as const, name: file, type: "image/png", size: 1 } } : {}) });
  const messages = [message(1, "Hello"), message(2, "the clock"), message(3, "", "Clock.png")];

  assert.deepEqual(matchingMessages(messages, " CLOCK ").map(m => m.id), [2, 3]);
  assert.deepEqual(matchingMessages(messages, "").map(m => m.id), [1, 2, 3]);
});

const offlineText = "{name} is offline and won't answer now. Your messages wait for it; if it doesn't come back in time, they show \"not delivered\".";

test("CLI-128 the header's light is on the bot's icon, hidden until the first status, and stays after the icon loads", () => {
  const header = chatHeader({ username: "mofid", t, onSearch: () => {}, onInfo: () => {}, tools: [] });
  const element = header.element as unknown as FakeElement;
  const light = () => all(element).find(child => child.className.startsWith("light"))!;
  assert.ok(light().hidden);

  header.showBot("Arcane", "/api/bots/1/icon?v=1");
  header.showStatus({ online: true, slow: true });

  const face = all(element).find(child => child.className === "face lit")!;
  assert.deepEqual(face.children.map(child => (child as FakeElement).tag), ["img", "span"]);
  assert.equal(light().className, "light slow");
  assert.equal(light().getAttribute("aria-label"), "Slow");
  assert.ok(!light().hidden);
});

test("CLI-91 the offline bar shows for an offline or never-seen bot and names it", () => {
  const bar = offlineBar("mofid", offlineText);
  const element = bar.element as unknown as FakeElement;
  assert.ok(element.hidden, "hidden before the first status");

  bar.update({ online: false, last_seen: "2026-11-26T10:00:00Z" }, false);
  assert.ok(!element.hidden);
  assert.match(element.textContent, /^@mofid is offline and won't answer now\./);
  assert.match(element.textContent, /not delivered/);
  assert.equal(element.getAttribute("role"), "status");

  bar.update({ online: false, last_seen: null }, false);
  assert.ok(!element.hidden, "a bot never seen is offline too");
});

test("CLI-91 the offline bar hides when the bot comes back or is suspended", () => {
  const bar = offlineBar("mofid", offlineText);
  const element = bar.element as unknown as FakeElement;
  bar.update({ online: false, last_seen: null }, false);

  bar.update({ online: true, last_seen: "2026-11-26T10:00:00Z" }, false);
  assert.ok(element.hidden);

  bar.update({ online: false, last_seen: null }, true);
  assert.ok(element.hidden, "a suspended bot shows its own error instead");
});

test("CLI-153 the console button shows only when the server gives a link, and opens only http(s)", () => {
  const header = chatHeader({ username: "mofid", t, onSearch: () => {}, onInfo: () => {}, tools: [] });
  const button = all(header.element as unknown as FakeElement).find(child => child.className === "round console")!;
  assert.ok(button.hidden, "hidden at first");
  header.showConsole("https://k3x9q2pc.dalans.ir/");
  assert.ok(!button.hidden, "shown for the builder");
  header.showConsole(null);
  assert.ok(button.hidden, "hidden again");
  header.showConsole("javascript:alert(1)");
  assert.ok(button.hidden, "a bad link is never shown");
  assert.equal(consoleLink("https://k3x9q2pc.dalans.ir/"), "https://k3x9q2pc.dalans.ir/");
  assert.equal(consoleLink("data:text/html,x"), null);
  assert.equal(consoleLink(undefined), null);
});

test("CLI-153 a bot of the builder with no link gets the builder's console; anyone else's bot does not", () => {
  const own = [{ username: "Mofidbot" }];
  assert.equal(consoleAddress("https://linked.dalans.ir/", "mofidbot", own, "https://pc.dalans.ir/"), "https://linked.dalans.ir/", "a linked site wins");
  assert.equal(consoleAddress(null, "mofidbot", own, "https://pc.dalans.ir/"), "https://pc.dalans.ir/", "no link: the console of the builder, any case");
  assert.equal(consoleAddress(null, "otherbot", own, "https://pc.dalans.ir/"), null, "not the builder's bot");
  assert.equal(consoleAddress(null, "mofidbot", own, null), null, "no console installed");
  assert.equal(consoleAddress(null, "mofidbot", null, "https://pc.dalans.ir/"), null, "not a builder");
});
