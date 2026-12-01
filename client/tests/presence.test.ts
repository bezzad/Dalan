// Rules: CLI-18, CLI-19, CLI-20, CLI-151, CLI-152
import assert from "node:assert/strict";
import { test } from "node:test";
import { Language } from "../src/i18n.ts";
import { BotAction, ReadPosition, stamp, ticks, type Message } from "../src/messages.ts";

function language(lang: "fa" | "en"): Language {
  const storage = { getItem: () => lang, setItem: () => {} };
  return new Language({ lang: "", dir: "" }, storage);
}

const now = new Date("2026-11-17T12:00:00Z");
const ago = (minutes: number) => new Date(now.getTime() - minutes * 60000).toISOString();

test("CLI-18 the read position is sent only when it moves forward", () => {
  const read = new ReadPosition();
  assert.equal(read.next(4, true), 4);

  assert.equal(read.next(4, true), null);
  assert.equal(read.next(6, true), 6);
});

test("CLI-18 a hidden page sends no read position until it is visible again", () => {
  const read = new ReadPosition();

  assert.equal(read.next(3, false), null);
  assert.equal(read.next(3, true), 3);
});

test("CLI-19 last seen in English", () => {
  const en = language("en");

  assert.equal(en.seen({ online: false, last_seen: ago(5) }, now), "last seen 5 minutes ago");
  assert.equal(en.seen({ online: false, last_seen: ago(0) }, now), "last seen just now");
  assert.equal(en.seen({ online: false, last_seen: ago(125) }, now), "last seen 2 hours ago");
  assert.match(en.seen({ online: false, last_seen: ago(3 * 24 * 60) }, now), /^last seen 14 Nov 2026$/);
  assert.equal(en.seen({ online: true, last_seen: ago(0) }, now), "online");
  assert.equal(en.seen({ online: false, last_seen: null }, now), "");
});

test("CLI-19 last seen in Persian uses Persian words and digits", () => {
  assert.equal(language("fa").seen({ online: false, last_seen: ago(5) }, now), "آخرین بازدید ۵ دقیقه پیش");
});

test("CLI-20 a message the bot never got has the not-delivered mark at the end", () => {
  const message: Message = { id: 1, version: 2, from: "user", text: "hi", date: now.toISOString(), not_delivered: true };

  assert.equal(stamp(message, "12:00", { edited: "edited", notDelivered: "⚠ not delivered" }), "12:00 · ⚠ not delivered");
});

const mine = (more: Partial<Message> = {}): Message => ({ id: 1, version: 1, from: "user", text: "hi", date: now.toISOString(), ...more });

test("CLI-152 a saved user message has one tick, one the bot got has two", () => {
  assert.equal(ticks(mine()), 1);
  assert.equal(ticks(mine({ version: 2, received: true })), 2);
});

test("CLI-152 no tick on a message that was not delivered, nor on a bot message", () => {
  assert.equal(ticks(mine({ not_delivered: true })), 0);
  assert.equal(ticks({ ...mine(), from: "bot" }), 0);
});

test("CLI-152 the ticks have texts for screen readers", () => {
  assert.equal(language("en").t("tickSent"), "sent");
  assert.equal(language("en").t("tickReceived"), "received by the bot");
});

test("CLI-151 an action shows until its time is over", () => {
  const action = new BotAction();
  action.set("typing", 5, 1000);

  assert.equal(action.current(1000), "actTyping");
  assert.equal(action.current(5999), "actTyping");
  assert.equal(action.current(6000), null);
});

test("CLI-151 the bot's message ends the action at once", () => {
  const action = new BotAction();
  action.set("typing", 5, 0);

  action.clear();

  assert.equal(action.current(1), null);
});

test("CLI-151 a new action replaces the old one and starts the time again", () => {
  const action = new BotAction();
  action.set("typing", 5, 0);

  action.set("upload_document", 5, 4000);

  assert.equal(action.current(8000), "actFile");
});

test("CLI-151 an unknown action shows nothing", () => {
  const action = new BotAction();
  action.set("dancing", 5, 0);
  assert.equal(action.current(1), null);
  action.set("toString", 5, 0);
  assert.equal(action.current(1), null);
});

test("CLI-151 the action words in English and Persian", () => {
  const en = language("en");
  const fa = language("fa");
  assert.equal(en.t("actTyping"), "typing");
  assert.equal(en.t("actPhoto"), "sending a photo");
  assert.equal(en.t("actRecordVoice"), "recording a voice message");
  assert.equal(fa.t("actFile"), "در حال ارسال فایل");
  assert.equal(fa.t("actTyping"), "در حال نوشتن");
});
