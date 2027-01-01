// Rules: CLI-226, CLI-89, CLI-90, CLI-74, CLI-05, CLI-06, CLI-07, CLI-13, CLI-14, CLI-15, CLI-16, CLI-17
import assert from "node:assert/strict";
import { test } from "node:test";
import {
  buttonAction, Chat, Chats, clock, commandMessage, currentKeyboard, fileView, firstFile, fitsSize, KeyboardState, merge, replyKeyboard, stamp, suggest,
  type FileInfo, type Message,
} from "../src/messages.ts";

/** A message whose version is its id, as when nothing was changed. */
const m = (id: number, from: "user" | "bot" = "bot", reply_keyboard?: string[][]): Message =>
  ({ id, version: id, from, text: `text ${id}`, date: "2026-11-16T12:00:00Z", ...(reply_keyboard ? { reply_keyboard } : {}) });

/** A change of message `id` that got version `version`. */
const change = (id: number, version: number, more: Partial<Message> = {}): Message => ({ ...m(id), version, ...more });

const ids = (list: readonly Message[]) => list.map(message => message.id);

/** A fake server: one chat with these messages, pages of `pageSize`, and a record of what was asked. */
function server(all: Message[], pageSize: number, pinned: Message | null = null) {
  const asked: { after?: number; before?: number }[] = [];
  const load = async (_botId: number, range: { after?: number; before?: number }) => {
    asked.push(range);
    const messages = range.after !== undefined
      ? all.filter(x => x.version > range.after!).sort((a, b) => a.version - b.version).slice(0, pageSize)
      : all.filter(x => range.before === undefined || x.id < range.before).slice(-pageSize);
    return { messages, pinned };
  };
  return { asked, load, chats: new Chats(load, pageSize) };
}

test("CLI-05 the same message twice is kept once", () => {
  assert.deepEqual(ids(merge([m(1), m(2)], [m(2), m(3)])), [1, 2, 3]);
});

test("CLI-05 messages that arrive out of order are shown in order", () => {
  assert.deepEqual(ids(merge(merge([m(3)], [m(5)]), [m(4)])), [3, 4, 5]);
});

test("CLI-05 an edit wins over the old copy, even when the old copy comes later", () => {
  const chat = new Chat();
  chat.add([m(1), m(2)]);

  chat.add([change(2, 5, { text: "new" })]);
  chat.add([m(2)]);

  assert.equal(chat.visible[1]!.text, "new");
});

test("CLI-05 a deleted message leaves the list", () => {
  const chat = new Chat();
  chat.add([m(1), m(2)]);

  chat.add([change(2, 3, { deleted: true })]);

  assert.deepEqual(ids(chat.visible), [1]);
});

test("CLI-05 a change to a message older than the loaded ones is not added", () => {
  const chat = new Chat();
  chat.add([m(50), m(51)]);

  chat.add([change(3, 60, { text: "edited" })]);

  assert.deepEqual(ids(chat.visible), [50, 51]);
  assert.equal(chat.version, 60);
});

test("CLI-06 opening a chat asks for the newest messages", async () => {
  const { asked, chats } = server([m(1), m(2), m(3)], 2);

  const chat = await chats.open(7);

  assert.deepEqual(asked, [{}]);
  assert.deepEqual(ids(chat.messages), [2, 3]);
});

test("CLI-06 a reconnect asks for the changes after the highest version", async () => {
  const all = [m(6), m(7)];
  const { asked, chats } = server(all, 10);
  const chat = await chats.open(7);
  all.push(m(8), change(6, 9, { text: "edited" }));

  await chats.sync();

  assert.deepEqual(asked[1], { after: 7 });
  assert.deepEqual(ids(chat.messages), [6, 7, 8]);
  assert.equal(chat.messages[0]!.text, "edited");
});

test("CLI-06 a full page makes the client ask again until a page is not full", async () => {
  const all = [m(1)];
  const { asked, chats } = server(all, 2);
  const chat = await chats.open(7);
  all.push(m(2), m(3), m(4), m(5), m(6));

  await chats.sync();

  assert.deepEqual(asked.slice(1), [{ after: 1 }, { after: 3 }, { after: 5 }]);
  assert.deepEqual(ids(chat.messages), [1, 2, 3, 4, 5, 6]);
});

test("CLI-06 a live message during a sync does not make the sync skip older changes", async () => {
  const asked: number[] = [];
  let chats!: Chats;
  chats = new Chats(async (botId, range) => {
    if (range.after === undefined) return { messages: [m(7)], pinned: null };
    asked.push(range.after);
    // Version 12 arrives live while the first sync answer is on its way.
    if (asked.length === 1) chats.receive(botId, m(12));
    return { messages: [m(8), m(9), m(10), m(11), m(12)].filter(x => x.version > range.after!).slice(0, 2), pinned: null };
  }, 2);
  const chat = await chats.open(7);

  await chats.sync();

  assert.deepEqual(asked, [7, 9, 11]);
  assert.deepEqual(ids(chat.messages), [7, 8, 9, 10, 11, 12]);
});

test("CLI-06 a live message for a chat that was never opened does not hide its history", async () => {
  const { asked, chats } = server([m(1), m(2), m(3)], 10);

  chats.receive(7, m(3));
  const chat = await chats.open(7);

  assert.deepEqual(asked, [{}]);
  assert.deepEqual(ids(chat.messages), [1, 2, 3]);
});

test("CLI-06 a live message that arrives while the chat opens is kept", async () => {
  let chats!: Chats;
  chats = new Chats(async botId => {
    chats.receive(botId, m(3));
    return { messages: [m(1), m(2)], pinned: null };
  }, 10);

  const chat = await chats.open(7);

  assert.deepEqual(ids(chat.messages), [1, 2, 3]);
});

test("CLI-06 older messages are loaded before the oldest one, until the start", async () => {
  const { asked, chats } = server([m(1), m(2), m(3), m(4), m(5)], 2);
  const chat = await chats.open(7);
  assert.equal(chat.reachedStart, false);

  await chats.loadOlder(7);
  await chats.loadOlder(7);

  assert.deepEqual(asked.slice(1), [{ before: 4 }, { before: 2 }]);
  assert.deepEqual(ids(chat.messages), [1, 2, 3, 4, 5]);
  assert.equal(chat.reachedStart, true);
});

test("CLI-06 a page that was cut by its size is not the start of the chat, and a sync asks again after it", async () => {
  // REL-86: the server gives at most two messages here, and says that there are more.
  const all = [1, 2, 3, 4, 5].map(id => m(id));
  const asked: { after?: number; before?: number }[] = [];
  const chats = new Chats(async (_, range) => {
    asked.push(range);
    const left = range.after !== undefined ? all.filter(x => x.version > range.after!) : all.filter(x => x.id < (range.before ?? Infinity));
    return { messages: range.after !== undefined ? left.slice(0, 2) : left.slice(-2), pinned: null, ...(left.length > 2 ? { more: true } : {}) };
  }, 100);

  const chat = await chats.open(7);
  assert.equal(chat.reachedStart, false);
  await chats.loadOlder(7);
  assert.equal(chat.reachedStart, false);
  await chats.loadOlder(7);
  assert.equal(chat.reachedStart, true);
  assert.deepEqual(ids(chat.messages), [1, 2, 3, 4, 5]);

  all.push(m(6), m(7), m(8), m(9), m(10));
  asked.length = 0;
  await chats.sync();
  assert.deepEqual(asked, [{ after: 5 }, { after: 7 }, { after: 9 }]);
  assert.deepEqual(ids(chat.messages), [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]);
});

test("CLI-06 an empty page ends the loading, whatever it says", async () => {
  const chats = new Chats(async (_, range) => ({ messages: range.before === undefined && range.after === undefined ? [m(3)] : [], pinned: null, more: true }), 100);
  const chat = await chats.open(7);
  assert.equal(await chats.find(7, 1), false);
  assert.equal(chat.reachedStart, true);
  await chats.sync();
});

test("CLI-07 the keyboard comes from the newest bot message that has one", () => {
  const list = [m(1, "user"), m(2, "bot", [["Yes", "No"]]), m(3, "user"), m(4, "bot")];

  assert.deepEqual(currentKeyboard(list), [["Yes", "No"]]);
});

test("CLI-07 an empty keyboard removes the buttons", () => {
  assert.deepEqual(currentKeyboard([m(2, "bot", [["Yes"]]), m(4, "bot", [])]), []);
});

test("CLI-07 no keyboard yet means no buttons", () => {
  assert.deepEqual(currentKeyboard([m(1, "user"), m(2, "bot")]), []);
});

test("CLI-07 the keyboard of a deleted message is not used", () => {
  // REL-24: the bot's delete takes the keyboard out of the stub.
  assert.deepEqual(currentKeyboard([m(1, "bot", [["Old"]]), { ...m(2, "bot"), deleted: true }]), [["Old"]]);
});

test("CLI-07 a deleted message that still carries a keyboard counts, also an empty one", () => {
  assert.deepEqual(currentKeyboard([m(1, "bot", [["Old"]]), { ...m(2, "bot", [["Menu"]]), deleted: true }]), [["Menu"]]);
  assert.deepEqual(currentKeyboard([m(1, "bot", [["Old"]]), { ...m(2, "bot", []), deleted: true }]), []);
});

test("CLI-07 the keyboard stays after a clear, with no message above it", () => {
  const { chats } = server([], 10);
  const chat = chats.of(7);
  chat.opened = true;
  chat.add([m(1), m(2, "bot", [["Menu"]]), m(3)]);

  chats.receive(7, change(3, 4, { text: "", deleted: true, cleared: true, reply_keyboard: [["Menu"]] }));

  assert.deepEqual(ids(chat.visible), []);
  assert.deepEqual(currentKeyboard(chat.messages), [["Menu"]]);
});

const stub = (id: number, version: number, more: Partial<Message> = {}) => change(id, version, { text: "", deleted: true, ...more });

/** A chat that holds these messages, and a page of older ones that is on its way until `arrive` is called. */
function olderOnItsWay(loaded: Message[], page: Message[]) {
  let arrive!: () => void;
  const wait = new Promise<void>(resolve => { arrive = resolve; });
  const chats = new Chats(async (_botId, range) => {
    if (range.before === undefined) return { messages: loaded, pinned: null };
    await wait;
    return { messages: page, pinned: null };
  }, loaded.length);
  return { chats, arrive };
}

test("CLI-226 an older page that was read before the delete does not bring the message back", async () => {
  const { chats, arrive } = olderOnItsWay([m(4), m(5)], [m(1), m(2), m(3)]);
  const chat = await chats.open(7);
  const older = chats.loadOlder(7);

  chats.receive(7, stub(3, 9));
  arrive();
  await older;

  assert.deepEqual(ids(chat.visible), [1, 2, 4, 5]);
});

test("CLI-226 an older page of a chat that was cleared meanwhile shows nothing", async () => {
  const { chats, arrive } = olderOnItsWay([m(4), m(5)], [m(1), m(2), m(3)]);
  const chat = await chats.open(7);
  const older = chats.loadOlder(7);

  chats.receive(7, stub(5, 9, { cleared: true }));
  arrive();
  await older;

  assert.deepEqual(ids(chat.visible), []);
  assert.equal(chat.reachedStart, true);
});

test("CLI-226 no copy of a deleted message shows again, whatever its version", () => {
  const chat = new Chat();
  chat.add([m(1), change(2, 8)]);

  chat.add([stub(2, 5)]);
  chat.add([change(2, 9, { text: "late" })]);

  assert.deepEqual(ids(chat.visible), [1]);
});

test("CLI-226 a clear on another device empties the list and the pinned bar, and later messages stay", () => {
  const { chats } = server([], 10);
  const chat = chats.of(7);
  chat.opened = true;
  chat.add([m(1), { ...m(2), pinned: true }, m(3), m(4)]);

  chats.receive(7, stub(3, 9, { cleared: true }));
  chats.receive(7, change(1, 10, { text: "late", pinned: true }));

  assert.deepEqual(ids(chat.visible), [4]);
  assert.equal(chat.pinned, null);
});

test("CLI-226 the answer of a clear that removed nothing has only an id", () => {
  const { chats } = server([], 10);
  const chat = chats.of(7);
  chat.opened = true;
  chat.add([m(1), m(2), m(3)]);

  chats.receive(7, { id: 2, cleared: true });

  assert.deepEqual(ids(chat.visible), [3]);
  assert.equal(chat.version, 3);
});

test("CLI-226 a device that slept drops what is below the oldest id of the server", async () => {
  // The chat was cleared up to 4; the stub was swept too, so only `oldest` tells it.
  let slept = false;
  const chats = new Chats(async () => slept
    ? { messages: [change(6, 20)], pinned: null, oldest: 6 }
    : { messages: [{ ...m(1), pinned: true }, m(2), m(3), m(4)], pinned: { ...m(1), pinned: true }, oldest: 1 }, 4);
  const chat = await chats.open(7);
  slept = true;

  await chats.sync();

  assert.deepEqual(ids(chat.visible), [6]);
  assert.equal(chat.pinned, null);
  assert.equal(chat.reachedStart, true);
});

test("CLI-226 a clear that arrives while the chat opens wins over the page", async () => {
  let chats!: Chats;
  chats = new Chats(async botId => {
    chats.receive(botId, stub(2, 9, { cleared: true }));
    return { messages: [m(1), m(2)], pinned: { ...m(1), pinned: true } };
  }, 10);

  const chat = await chats.open(7);

  assert.deepEqual(ids(chat.visible), []);
  assert.equal(chat.pinned, null);
});

test("CLI-13 a callback button sends a press and a url button opens the link", () => {
  assert.deepEqual(buttonAction({ text: "A", callback_data: "a" }), { press: "a" });
  assert.deepEqual(buttonAction({ text: "Site", url: "https://dalanet.ir" }), { open: "https://dalanet.ir" });
});

test("CLI-14 the pinned message of the newest page answer is the bar, even when it is older than the page", async () => {
  const pinned = { ...m(1), pinned: true };
  const { chats } = server([pinned, m(2), m(3)], 2, pinned);

  const chat = await chats.open(7);

  assert.equal(chat.pinned?.id, 1);
});

test("CLI-14 a click on the bar loads older pages until the pinned message is there", async () => {
  const pinned = { ...m(2), pinned: true };
  const { chats } = server([m(1), pinned, m(3), m(4), m(5), m(6)], 2, pinned);
  await chats.open(7);

  assert.equal(await chats.find(7, 2), true);
  assert.ok(ids(chats.of(7).visible).includes(2));
  assert.equal(await chats.find(7, 5), true, "a loaded message needs no page");
});

test("CLI-14 a pinned message older than the history loads to the start and is not found", async () => {
  const { chats } = server([m(3), m(4), m(5)], 2, { ...m(1), pinned: true });
  await chats.open(7);

  assert.equal(await chats.find(7, 1), false);
  assert.ok(chats.of(7).reachedStart);
});

test("CLI-14 the pin moves to the newly pinned message", () => {
  const chat = new Chat();
  chat.add([m(1), { ...m(2), pinned: true }]);

  chat.add([change(2, 3)]);
  chat.add([change(1, 4, { pinned: true })]);

  assert.equal(chat.pinned?.id, 1);
});

test("CLI-14 an unpin or a delete clears the bar", () => {
  const chat = new Chat();
  chat.add([{ ...m(2), pinned: true }]);
  chat.add([change(2, 3)]);
  assert.equal(chat.pinned, null);

  chat.add([change(2, 4, { pinned: true })]);
  chat.add([change(2, 5, { pinned: true, deleted: true })]);
  assert.equal(chat.pinned, null);
});

test("CLI-15 choosing a command sends it as a message", () => {
  assert.equal(commandMessage("help"), "/help");
});

test("CLI-16 each kind of file has its view", () => {
  const file = (kind: FileInfo["kind"]): FileInfo => ({ id: "x", kind, name: "f", type: "", size: 1 });

  assert.deepEqual(["photo", "voice", "audio", "video", "document"].map(kind => fileView(file(kind as FileInfo["kind"]))),
    ["image", "player", "player", "video", "link"]);
});

test("CLI-16 the kind of view: photo, PNG document, HTML document, voice, video and PDF", () => {
  const doc = (name: string, type: string): FileInfo => ({ id: "x", kind: "document", name, type, size: 1 });
  const files: FileInfo[] = [
    { id: "x", kind: "photo", name: "p.jpg", type: "image/jpeg", size: 1 }, doc("chart.png", "image/png"),
    doc("report.html", "text/html"), { id: "x", kind: "voice", name: "v.ogg", type: "audio/ogg", size: 1 },
    { id: "x", kind: "video", name: "v.mp4", type: "video/mp4", size: 1 }, doc("a.pdf", "application/pdf"),
  ];
  assert.deepEqual(files.map(fileView), ["image", "image", "html", "player", "video", "link"]);
});

test("CLI-89 picture documents of the SEC-12 inline types show as pictures; SVG stays a download", () => {
  const doc = (name: string, type: string): FileInfo => ({ id: "x", kind: "document", name, type, size: 1 });
  for (const type of ["image/jpeg", "image/png", "image/gif", "image/webp", "IMAGE/PNG"]) assert.equal(fileView(doc("a", type)), "image", type);
  for (const type of ["image/svg+xml", "image/tiff", "image/heic"]) assert.equal(fileView(doc("a", type)), "link", type);
});

test("CLI-90 an HTML document, or one with no clear type named .html or .htm, is an HTML card", () => {
  const doc = (name: string, type: string): FileInfo => ({ id: "x", kind: "document", name, type, size: 1 });
  assert.equal(fileView(doc("sprint-review.html", "text/html")), "html");
  assert.equal(fileView(doc("x", "text/html; charset=utf-8")), "html");
  assert.equal(fileView(doc("page.HTM", "application/octet-stream")), "html");
  assert.equal(fileView(doc("page.html", "")), "html");
  assert.equal(fileView(doc("page.html", "text/plain")), "link", "a clear other type wins over the name");
  assert.equal(fileView(doc("page.txt", "")), "link");
});

test("CLI-16 a voice length reads as minutes and seconds", () => {
  assert.equal(clock(65), "1:05");
  assert.equal(clock(7), "0:07");
  assert.equal(clock(3723), "1:02:03");
  assert.equal(clock(-1), "0:00");
});

test("CLI-47 a pasted screenshot gets a name; text alone is no file", () => {
  const rename = (file: File, name: string) => new File([file], name, { type: file.type });
  assert.equal(firstFile([new File(["x"], "image.png", { type: "image/png" })], rename)?.name, "image.png");
  assert.equal(firstFile([new File(["x"], "", { type: "image/jpeg" })], rename)?.name, "image.jpg");
  assert.equal(firstFile([new File(["x"], "report.pdf", { type: "application/pdf" })], rename)?.name, "report.pdf");
  assert.equal(firstFile([], rename), null);
});

test("CLI-07 rows stay as sent, with their styles and options", () => {
  const rows = [["1", "2", "3", "4", "5"], ["6", "7", "8", "9"], ["a", "b", "➕"]];
  const message: Message = { ...m(3, "bot", rows), reply_keyboard_options: { resize: true, styles: [[null, null, null, null, null], [null, null, null, null], [null, null, "success"]] } };
  const keyboard = replyKeyboard([m(1, "bot", [["Old"]]), message])!;
  assert.deepEqual(keyboard.rows.map(row => row.length), [5, 4, 3]);
  assert.equal(keyboard.rows[2]![2]!.style, "success");
  assert.equal(keyboard.rows[0]![0]!.style, null);
  assert.deepEqual([keyboard.messageId, keyboard.resize, keyboard.persistent, keyboard.oneTime], [3, true, false, false]);
  assert.equal(replyKeyboard([message, m(4, "bot", [])]), null);
});

test("CLI-07 a one-time keyboard hides after a tap and the ⌨ button brings it back; a new one shows again", () => {
  const state = new KeyboardState();
  const oneTime = replyKeyboard([{ ...m(2, "bot", [["Yes"]]), reply_keyboard_options: { one_time: true } }])!;
  assert.equal(state.visible(oneTime), true);
  state.tapped(oneTime);
  assert.equal(state.visible(oneTime), false);
  assert.equal(state.hasToggle(oneTime), true);
  state.toggle(oneTime);
  assert.equal(state.visible(oneTime), true);
  state.toggle(oneTime);
  assert.equal(state.visible(oneTime), false);
  assert.equal(state.visible(replyKeyboard([m(5, "bot", [["New"]])])), true);
});

test("CLI-07 a persistent keyboard cannot hide and has no ⌨ button", () => {
  const state = new KeyboardState();
  const persistent = replyKeyboard([{ ...m(2, "bot", [["Yes"]]), reply_keyboard_options: { persistent: true, one_time: true } }])!;
  state.tapped(persistent);
  assert.equal(state.visible(persistent), true);
  assert.equal(state.hasToggle(persistent), false);
});

test("CLI-16 a file over the limit is refused before it is sent", () => {
  assert.equal(fitsSize(20 * 1024 * 1024, 20), true);
  assert.equal(fitsSize(20 * 1024 * 1024 + 1, 20), false);
});

test("CLI-17 an edited message has the edited mark", () => {
  const words = { edited: "edited", notDelivered: "not delivered" };
  assert.equal(stamp(m(1), "12:00", words), "12:00");
  assert.equal(stamp({ ...m(1), edited: "2026-11-16T12:05:00Z" }, "12:00", words), "12:00 · edited");
});

test("CLI-74 suggestions: all on a slash, the start without case, the bot's order", () => {
  const commands = [{ command: "start" }, { command: "ticket" }, { command: "help" }];

  assert.deepEqual(suggest(commands, "/").map(c => c.command), ["start", "ticket", "help"]);
  assert.deepEqual(suggest(commands, "/TiC").map(c => c.command), ["ticket"]);
  assert.deepEqual(suggest(commands, "/t").map(c => c.command), ["ticket"]);
});

test("CLI-74 suggestions: none after a space, for no match, for other text or for no commands", () => {
  const commands = [{ command: "ticket" }];

  assert.deepEqual(suggest(commands, "/ticket 12"), []);
  assert.deepEqual(suggest(commands, "/xyz"), []);
  assert.deepEqual(suggest(commands, "ticket"), []);
  assert.deepEqual(suggest(commands, ""), []);
  assert.deepEqual(suggest([], "/"), []);
  assert.deepEqual(suggest(commands, "/icket"), []);
});

test("CLI-229 CLI-230 reply buttons keep the matching icon, style and exact sent text on a cleared message", () => {
  const options = { icons: [[null, "star"], ["logo"]], icon_only: [[false, true], [false]], styles: [[null, "danger" as const]] };
  const message = { ...m(1, "bot", [["♻️", "  سفارش‌ها"], ["Shop"]]), deleted: true, reply_keyboard_options: options };
  assert.deepEqual(replyKeyboard([message])?.rows, [
    [{ text: "♻️", style: null }, { text: "  سفارش‌ها", style: "danger", icon: "star", icon_only: true }],
    [{ text: "Shop", style: null, icon: "logo", icon_only: false }],
  ]);
  assert.deepEqual(currentKeyboard([message]), message.reply_keyboard);
  assert.deepEqual(replyKeyboard([m(2, "bot", [["♻️"]])])?.rows, [[{ text: "♻️", style: null }]]);
});

test("CLI-229 CLI-234 a reply button has the SVG of its own message, and a name of the language is no icon", () => {
  const keyboard = (icons?: Record<string, string>) => replyKeyboard([{ ...m(1, "bot", [["A", "B", "C"]]), ...(icons ? { icons } : {}),
    reply_keyboard_options: { icons: [["r", "constructor", "__proto__"]] } }])!.rows[0]!.map(button => (button as { svg?: string }).svg);
  assert.deepEqual(keyboard({ r: "<svg/>" }), ["<svg/>", undefined, undefined]);
  assert.deepEqual(keyboard(JSON.parse('{"__proto__": "<svg>1</svg>", "constructor": "<svg>2</svg>"}') as Record<string, string>),
    [undefined, "<svg>2</svg>", "<svg>1</svg>"]);
  assert.deepEqual(keyboard(), [undefined, undefined, undefined]);
});
