// Rules: CLI-187, CLI-23, CLI-24, CLI-25, CLI-30, CLI-33, CLI-34
import assert from "node:assert/strict";
import { test } from "node:test";
import { readFileSync } from "node:fs";
import { ApiError } from "../src/caller.ts";
import { errorText } from "../src/app.ts";
import { texts } from "../src/i18n.ts";
import { asksBeforePrivate, botByUsername, takeSaved, siteChoices, builderView, keysShown, TokenHandOver, cleanValue, groupSettings, utc, type Setting } from "../src/panels.ts";

test("CLI-23 a verified phone builds with no request: the phone note, the refused note or the bots", () => {
  // AUTH-39: the server makes every verified phone a builder. A phone that is not one (the admin turned
  // Identity:AutoBuilder off) gets a note, not a request button and not "waiting".
  assert.equal(builderView({ builder: "none", admin: false, has_phone: true }), "closed");
  assert.equal(builderView({ builder: "requested", admin: false, has_phone: true }), "closed");
  assert.equal(builderView({ builder: "approved", admin: false, has_phone: true }), "bots");
  assert.equal(builderView({ builder: "none", admin: true, has_phone: true }), "bots");
  assert.equal(builderView({ builder: "none", admin: false, has_phone: false }), "phone");
  assert.equal(builderView({ builder: "requested", admin: false, has_phone: false }), "phone");
  assert.equal(builderView({ builder: "refused", admin: false, has_phone: true }), "refused");
});

test("CLI-34 a user with no phone is asked to verify one before the builder request", () => {
  assert.equal(builderView({ builder: "none", admin: false, has_phone: false }), "phone");
  assert.equal(texts.fa.verifyPhone.length > 0 && texts.en.verifyPhone.length > 0, true);
});

test("CLI-33 email and phone errors have their own texts in both languages", () => {
  for (const code of ["bad_email", "email_wait", "email_limit", "email_unavailable", "phone_required", "phone_taken", "has_phone"]) {
    const key = errorText(new ApiError(400, code));
    assert.notEqual(key, "failed", code);
    assert.notEqual(texts.fa[key], texts.en[key]);
  }
});

test("CLI-33 the email code note tells to check the spam folder", () => {
  assert.match(texts.fa.emailCodeSent, /اسپم/);
  assert.match(texts.en.emailCodeSent, /spam/);
});

test("CLI-24 a new token reaches its own bot's page once", () => {
  const hand = new TokenHandOver();
  hand.give({ id: 5, username: "weather_bot", name: "Weather", token: "5:secret" });
  assert.equal(hand.take(5)?.token, "5:secret");
  assert.equal(hand.take(5), null, "a reload does not show it again");
});

test("CLI-49 one bot's token is never shown on another bot's page", () => {
  const hand = new TokenHandOver();
  hand.give({ id: 9, username: "other_bot", name: "Other", token: "9:secret" });
  assert.equal(hand.take(4), null);
  assert.equal(hand.take(9), null, "dropped once another page was opened");
});

test("CLI-154 turning Private on asks first; turning it off does not", () => {
  assert.equal(asksBeforePrivate(true), true);
  assert.equal(asksBeforePrivate(false), false);
});

test("CLI-187 made private on the page, the bot keeps the server's passkey_site, so the Passkey switch is not disabled", () => {
  const current = { id: 4, private: false, showcase: null as string | null, passkey: false, passkey_site: null as string | null };
  const saved = { id: 4, private: true, showcase: null, passkey: false, passkey_site: "homepc" };
  const same = takeSaved(current, saved);
  assert.equal(same, current, "the same object, so draw() sees it");
  assert.equal(current.private, true);
  assert.equal(current.passkey_site, "homepc");
});

test("CLI-155 the linked app choice: none first, then each site, the linked one chosen", () => {
  const sites = [{ name: "homepc" }, { name: "shop" }];
  assert.deepEqual(siteChoices(sites, "shop"),
    [{ value: "", chosen: false }, { value: "homepc", chosen: false }, { value: "shop", chosen: true }]);
  assert.deepEqual(siteChoices(sites, null)[0], { value: "", chosen: true });
  assert.equal(siteChoices([], "oldpc").at(-1)?.chosen, true, "a linked name not in the list stays chosen");
});

test("CLI-49 the page finds its bot by username, without regard to case", () => {
  const bots = [{ id: 4, username: "mofidbot" }, { id: 9, username: "Other_Bot" }];
  assert.equal(botByUsername(bots, "other_bot")?.id, 9);
  assert.equal(botByUsername(bots, "nobody_bot"), null);
});

test("CLI-25 settings are grouped by section", () => {
  const setting = (key: string): Setting => ({ key, value: "1", start: "1", changed: false, kind: "number", restart: false });

  const groups = groupSettings([setting("Relay:MaxTextLength"), setting("Admin:PageSize"), setting("Relay:BotOnlineSeconds")]);

  assert.deepEqual(groups.map(([name, list]) => [name, list.map(s => s.key)]),
    [["Admin", ["Admin:PageSize"]], ["Relay", ["Relay:MaxTextLength", "Relay:BotOnlineSeconds"]]]);
});

test("CLI-25 a value is checked by its kind before it is sent", () => {
  assert.equal(cleanValue("number", "abc"), null);
  assert.equal(cleanValue("number", "0"), null);
  assert.equal(cleanValue("number", "-3"), null);
  assert.equal(cleanValue("number", " 42 "), "42");
  assert.equal(cleanValue("switch", "yes"), null);
  assert.equal(cleanValue("switch", "false"), "false");
  assert.equal(cleanValue("text", "fcm.googleapis.com"), "fcm.googleapis.com");
});

test("CLI-25 access log times are shown in UTC", () => {
  assert.equal(utc("2026-11-17T12:00:05.123+00:00"), "2026-11-17 12:00:05 UTC");
});

test("CLI-25 a suspended bot is named in the chat in both languages", () => {
  const key = errorText(new ApiError(403, "bot_suspended"));

  assert.equal(key, "botSuspended");
  assert.ok(texts.fa[key].length > 0 && texts.en[key].length > 0);
});


test("CLI-30 the keys part shows in the account only for an approved builder or an admin", () => {
  assert.equal(keysShown({ builder: "approved", admin: false, has_phone: true }), true);
  assert.equal(keysShown({ builder: "none", admin: true, has_phone: true }), true);
  for (const builder of ["none", "requested", "refused"] as const) assert.equal(keysShown({ builder, admin: false, has_phone: true }), false);
});

test("CLI-30 My bots and My apps do not link to Access keys", () => {
  for (const file of ["../src/builder.ts", "../src/apps.ts", "../src/appPage.ts"]) {
    assert.doesNotMatch(readFileSync(new URL(file, import.meta.url), "utf8"), /account\/keys|keysLink/);
  }
});
