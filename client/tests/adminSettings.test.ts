// Rules: CLI-25, CLI-83, CLI-207, CLI-208
// The admin settings page: every real setting has one topic and Persian words, and the checks of an entry. What the page
// shows and sends is tested in tests/client-e2e/adminSettings.spec.ts.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { pageDigits } from "../src/digits.ts";
import { texts } from "../src/i18n.ts";
import { glyphs } from "../src/icon.ts";
import { flagsValue, listWords, settingDiffers, settingEntry, settingWords, type Setting } from "../src/panels.ts";
import { dashboardTarget, topicPath, type SettingsUser } from "../src/settings/model.ts";
import { settingTopics, topicKeys, topicViews, viewSettings } from "../src/settings/topics.ts";
import { persianUnits, unitName } from "../src/settings/units.ts";

type Words = { fa: string; en: string };
type Description = { unit: string; help: Words; control?: string; options?: { value: string; name: Words }[] };
const described = JSON.parse(readFileSync(new URL("../../src/Admin/Dalan.Admin/Settings/settings.json", import.meta.url), "utf8")) as Record<string, Description>;
const make = (key: string, more: Partial<Setting> = {}): Setting => ({ key, value: "5", start: "5", changed: false, kind: "number", restart: false, ...more });

test("CLI-83 every described setting is in exactly one group of one topic", () => {
  const placed = settingTopics.flatMap(topicKeys);
  const count = new Map<string, number>();
  for (const key of placed) count.set(key, (count.get(key) ?? 0) + 1);
  assert.deepEqual(Object.keys(described).filter(key => !count.has(key)), [], "these settings need a topic in client/src/settings/topics.ts");
  assert.deepEqual([...count].filter(([, times]) => times > 1).map(([key]) => key), [], "in more than one place");
  assert.deepEqual(placed.filter(key => !(key in described)), [], "not a setting any more");
});

test("CLI-83 a topic has an address, an icon, and its words in both languages", () => {
  assert.equal(new Set(settingTopics.map(topic => topic.id)).size, settingTopics.length);
  for (const topic of settingTopics) {
    assert.match(topic.id, /^[a-z]+(-[a-z]+)*$/);
    assert.ok(topic.glyph in glyphs, topic.id);
    assert.ok(topic.groups.length > 0, topic.id);
    for (const text of [topic.name, topic.help, ...topic.groups.map(group => group.title)]) {
      assert.match(text.fa, /[\u0600-\u06FF]/, topic.id);
      assert.doesNotMatch(text.en, /[\u0600-\u06FF]|iran/i, topic.id);
      for (const words of [text.fa, text.en]) assert.doesNotMatch(words, /[.۔]$/, `${topic.id}: ${words}`);
    }
  }
});

test("CLI-83 the topics hold what the server listed, in their order, with the number of changed ones", () => {
  const views = topicViews([make("Dalan:IpRequestLimit"), make("Identity:PasswordMaxLength", { changed: true }), make("Identity:PasswordTries"),
    make("Identity:PasswordMinLength", { changed: true })]);
  assert.deepEqual(views.map(view => [view.topic.id, view.changed]), [["login", 2], ["limits", 0]]);
  assert.deepEqual(viewSettings(views[0]!).map(setting => setting.key), ["Identity:PasswordMinLength", "Identity:PasswordTries", "Identity:PasswordMaxLength"]);
  assert.deepEqual(views[0]!.advanced.map(setting => setting.key), ["Identity:PasswordMaxLength"]);
});

test("CLI-83 a setting this client does not know is in Other settings, the last topic", () => {
  const views = topicViews([make("Relay:SomeNewLimit"), make("Relay:MaxTextLength")]);
  assert.deepEqual(views.map(view => view.topic.id), ["bots", "other"]);
  assert.deepEqual(viewSettings(views[1]!).map(setting => setting.key), ["Relay:SomeNewLimit"]);
});

test("CLI-83 a topic's address opens it for an admin only; an unknown topic is Not found", () => {
  const admin: SettingsUser = { builder: "none", admin: true, has_phone: true, has_password: true, has_github: false, email: null };
  for (const topic of settingTopics) {
    const path = topicPath(topic.id);
    assert.equal(path, `/dashboard/admin/settings/${topic.id}`);
    assert.deepEqual(dashboardTarget(path, "", admin, true), { section: "adminSettings", path, sub: topic.id });
    assert.equal(dashboardTarget(path, "", { ...admin, admin: false }, true).notFound, true);
  }
  assert.equal(dashboardTarget("/dashboard/admin/settings/nothing", "", admin, true).notFound, true);
});

test("CLI-207 every unit has a Persian word; English keeps the unit", () => {
  const units = [...new Set(Object.values(described).map(each => each.unit).filter(Boolean))];
  assert.deepEqual(units.filter(unit => !(unit in persianUnits)), []);
  for (const unit of units) assert.match(unitName(unit, "fa"), /^[\u0600-\u06FF\u200c]+$/, unit);
  assert.equal(unitName("days", "en"), "days");
});

/** The settings whose help, in one of the languages, has one of these words. */
const helpsWith = (words: (key: string) => RegExp | null): string[] => Object.entries(described).flatMap(([key, each]) => {
  const wrong = words(key);
  return wrong ? (["fa", "en"] as const).filter(lang => wrong.test(each.help[lang])).map(lang => `${key} ${lang}`) : [];
});

test("CLI-207 no help asks to separate with a comma: a list has chips and flags have check boxes", () => {
  assert.deepEqual(helpsWith(() => /comma|ویرگول/i), []);
});

test("CLI-207 no help names a stored value that its control shows in words", () => {
  assert.deepEqual(helpsWith(() => /\b(true|false)\b/i), []);
  assert.deepEqual(helpsWith(key => {
    const hidden = (described[key]!.options ?? []).filter(option => option.name.en !== option.value).map(option => option.value);
    return hidden.length ? new RegExp(`\\b(${hidden.join("|")})\\b`) : null;
  }), []);
});

test("CLI-207 no help holds an internal code", () => {
  assert.deepEqual(helpsWith(() => /[a-z]_[a-z]|\b(userinfo|authorize)\b/i), []);
});

test("CLI-25 CLI-207 a number takes both digit kinds and must be in its range", () => {
  const days = make("Admin:AccessLogRetentionDays", { value: "180", start: "180", min: 30, max: 3650, unit: "days" });
  assert.equal(settingEntry(days, " ۲۰۰ "), "200");
  assert.equal(settingEntry(days, "٣٠"), "30");
  assert.equal(settingEntry(days, "0200"), "200");
  for (const wrong of ["abc", "", "29", "3651", "-40", "1.5"]) assert.equal(settingEntry(days, wrong), null, wrong);
  assert.equal(settingDiffers(days, "۱۸۰"), false);
  assert.equal(settingDiffers(days, "180 "), false);
  for (const other of ["181", "abc", ""]) assert.equal(settingDiffers(days, other), true, other);
  // A stored 0 (no notice template) is not a wrong entry as long as nobody changes it.
  const id = make("Notification:SmsIr:NoticeTemplateId", { value: "0", start: "0", control: "id" });
  assert.equal(settingDiffers(id, "0"), false);
  assert.equal(settingEntry(id, "123456"), "123456");
  assert.equal(pageDigits("180", "fa"), "۱۸۰");
  assert.equal(pageDigits("180", "en"), "180");
});

test("CLI-207 a list is saved in its stored form, and check boxes in the order of their options", () => {
  const words = make("Identity:DeleteConfirmWords", { kind: "text", control: "list", value: "DELETE, حذف" });
  assert.deepEqual(listWords(" a ,b،, c"), ["a", "b", "c"]);
  assert.equal(settingEntry(words, "حذف،remove"), "حذف,remove");
  assert.equal(settingDiffers(words, "DELETE,حذف"), false);
  const option = (value: string) => ({ value, name: { fa: value, en: value } });
  const fields = make("Identity:SignupFields", { kind: "text", control: "flags", value: "contact,username", options: ["username", "password", "contact"].map(option) });
  assert.equal(flagsValue(fields, ["contact", "username"]), "username,contact");
  assert.equal(flagsValue(fields, ["newer", "password"]), "password,newer");
  assert.equal(settingEntry(make("Admin:SiteUrl", { kind: "text", control: "url" }), " https://a.example "), "https://a.example");
});

test("CLI-207 CLI-208 a value in words: never True, False or a unit in English in Persian", () => {
  const say = (setting: Setting, value: string, lang: "fa" | "en") => settingWords(setting, value, lang,
    { on: texts[lang].on, off: texts[lang].off, empty: texts[lang].settingEmpty }, value => new Intl.NumberFormat(lang === "fa" ? "fa-IR" : "en-GB").format(value));
  const builder = make("Identity:AutoBuilder", { kind: "switch" });
  for (const value of ["true", "True"]) assert.equal(say(builder, value, "fa"), "روشن");
  assert.equal(say(builder, "False", "en"), "Off");
  assert.equal(say(make("a", { unit: "days" }), "3650", "fa"), "۳٬۶۵۰ روز");
  for (const [unit, one] of [["days", "1 day"], ["tries", "1 try"], ["addresses", "1 address"], ["passes", "1 pass"], ["MB", "1 MB"], ["bytes", "1 byte"]] as const)
    assert.equal(say(make("a", { unit }), "1", "en"), one);
  assert.equal(say(make("a", { control: "id" }), "123456", "fa"), "123456");
  assert.equal(say(make("a", { kind: "text", control: "list" }), "a,b", "fa"), "a، b");
  assert.equal(say(make("a", { kind: "text" }), "", "en"), "empty");
});

test("CLI-83 CLI-207 CLI-208 every new text in both languages", () => {
  for (const key of ["settingsChanged", "settingsOnlyChanged", "settingsAdvanced", "startValue", "settingEmpty", "settingRange", "settingRangeWrong",
    "settingIdWrong", "settingFromTo", "settingAddWord", "settingAdd", "settingRemoveWord", "reset", "adminSettingsHelp"] as const) {
    assert.ok(texts.fa[key] && texts.en[key], key);
    assert.notEqual(texts.fa[key], texts.en[key], key);
    const holes = (text: string) => [...text.matchAll(/\{\w+\}/g)].map(match => match[0]).sort();
    assert.deepEqual(holes(texts.fa[key]), holes(texts.en[key]), key);
  }
});
