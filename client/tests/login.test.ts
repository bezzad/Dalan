// Rules: CLI-36, CLI-62, CLI-95, CLI-172
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { loginErrorText } from "../src/app.ts";
import { texts } from "../src/i18n.ts";
import { clock, isReturning, loginErrorKey, loginLayout, loginOrder, markReturning } from "../src/login.ts";

const settings = { dev_login: false, email_login: true, github_login: true, password_min_length: 8, name_max_length: 64 };

test("CLI-36 a new browser gets SMS, GitHub, email", () => {
  assert.deepEqual(loginOrder(settings, false), ["sms", "github", "email"]);
});

test("CLI-36 a returning browser gets GitHub, email, SMS", () => {
  assert.deepEqual(loginOrder(settings, true), ["github", "email", "sms"]);
});

test("CLI-36 a way that is off has no button", () => {
  assert.deepEqual(loginOrder({ ...settings, github_login: false }, true), ["email", "sms"]);
  assert.deepEqual(loginOrder({ ...settings, email_login: false, github_login: false }, false), ["sms"]);
});

test("CLI-36 the browser is returning after a login, and storage that fails is a new browser", () => {
  const saved = new Map<string, string>();
  const storage = { getItem: (key: string) => saved.get(key) ?? null, setItem: (key: string, value: string) => void saved.set(key, value) };
  assert.equal(isReturning(storage), false);
  markReturning(storage);
  assert.equal(saved.get("dalan.returning"), "1");
  assert.equal(isReturning(storage), true);

  const broken = { getItem: (): string | null => { throw new Error("blocked"); }, setItem: () => { throw new Error("blocked"); } };
  assert.equal(isReturning(broken), false);
  assert.doesNotThrow(() => markReturning(broken));
});

test("CLI-36 SMS and email are buttons like GitHub, with a way back", () => {
  const source = readFileSync(new URL("../src/login.ts", import.meta.url), "utf8");
  assert.match(source, /class: `button way \$\{way\}`/);
  assert.match(source, /class: "button way github"/);
  assert.match(source, /t\("back"\)/);
});

test("CLI-36 the GitHub button opens the server's start address", () => {
  const source = readFileSync(new URL("../src/login.ts", import.meta.url), "utf8");
  assert.match(source, /href: "\/api\/auth\/github"/);
  // The mark is drawn inline, never loaded from another host.
  assert.doesNotMatch(source, /https:\/\/(?!www\.w3\.org)/);
});

test("CLI-36 every GitHub login error has its own text in both languages", () => {
  for (const code of ["github_state", "github_denied", "github_no_email", "github_unavailable", "suspended"]) {
    const key = loginErrorText(`?login_error=${code}`);
    assert.ok(key && key !== "failed", code);
    assert.notEqual(texts.fa[key], texts.en[key]);
  }
});

test("CLI-36 the error text of an unreachable GitHub says to use email or SMS", () => {
  assert.equal(loginErrorText("?login_error=github_unavailable"), "githubUnavailable");
  assert.equal(texts.en.githubUnavailable, "GitHub cannot be reached now. Log in by email or SMS.");
});

test("CLI-36 no login_error in the address shows no error", () => {
  assert.equal(loginErrorText(""), null);
  assert.equal(loginErrorText("?x=1"), null);
  assert.equal(loginErrorText("?login_error=something_new"), "failed");
});

test("CLI-62 the card opens with the password form and the other ways come under it, each with a logo", () => {
  const layout = loginLayout(settings, false);
  assert.equal(layout.first, "password");
  assert.deepEqual(layout.others, [{ way: "sms", logo: "phone" }, { way: "github", logo: "github" }, { way: "email", logo: "envelope" }]);
  assert.deepEqual(loginLayout({ ...settings, github_login: false, email_login: false }, true).others, [{ way: "sms", logo: "phone" }]);
});

test("CLI-62 the gate is above the card and the password form is not behind a button", () => {
  const source = readFileSync(new URL("../src/login.ts", import.meta.url), "utf8");
  assert.match(source, /gate\(\)/);
  const css = readFileSync(new URL("../public/app.css", import.meta.url), "utf8");
  for (const box of ["\\.login-logo", "\\.mark"]) assert.match(css, new RegExp(`^${box} \\{[^}]*background: var\\(--logo-tile\\);[^}]*color: var\\(--on-logo-tile\\);`, "m"));
  const tokens = readFileSync(new URL("../../ui/tokens.css", import.meta.url), "utf8");
  assert.match(tokens, /--logo-tile: #0b7a61;/);
  assert.match(tokens, /--on-logo-tile: #ffffff;/);
  assert.doesNotMatch(source, /"byPassword"/);
  assert.match(source, /password\(\),/);
  assert.ok(texts.fa.or.length > 0 && texts.en.or.length > 0);
});

// Rule: CLI-61
test("CLI-61 the countdown reads m:ss, and h:mm:ss from an hour", () => {
  assert.equal(clock(120), "2:00");
  assert.equal(clock(1680), "28:00");
  assert.equal(clock(5), "0:05");
  assert.equal(clock(82800), "23:00:00");
});

test("CLI-61 the code screen can send again, and no text says tomorrow", () => {
  const source = readFileSync(new URL("../src/login.ts", import.meta.url), "utf8");
  assert.match(source, /t\("sendAgain"\)/);
  assert.match(source, /retry_in/);
  assert.match(source, /retryAfter/);
  for (const lang of [texts.en, texts.fa]) {
    for (const [key, text] of Object.entries(lang)) {
      if (/^(sms|email)/.test(key)) assert.doesNotMatch(text, /tomorrow|فردا/, key);
    }
  }
  assert.match(texts.en.tryAgainIn, /\{time\}/);
  assert.match(texts.fa.tryAgainIn, /\{time\}/);
});

test("CLI-95 a new email address shows, above the name box, that this makes a new account and how to add the email instead", () => {
  const login = readFileSync(new URL("../src/login.ts", import.meta.url), "utf8");
  // The note is hidden until the server asks for a name, and only on the email way.
  assert.match(login, /const newAccount = h\("p", \{ class: "note", hidden: true \}, t\("newAccountNote"\)\);/);
  assert.match(login, /newAccount\.hidden = channel !== "email";/);
  assert.match(login, /newAccount, nameField,/);
  assert.match(texts.en.newAccountNote, /new account/);
  assert.match(texts.en.newAccountNote, /mobile number/);
  assert.match(texts.en.newAccountNote, new RegExp(texts.en.sectionProfile));
  assert.match(texts.fa.newAccountNote, /حساب تازه/);
  assert.match(texts.fa.newAccountNote, new RegExp(texts.fa.sectionProfile));
});

test("CLI-123 the Google button shows only when the admin turned it on, after SMS for a new browser", () => {
  assert.deepEqual(loginOrder(settings, false), ["sms", "github", "email"]);
  assert.deepEqual(loginOrder({ ...settings, google_login: true }, false), ["sms", "google", "github", "email"]);
  assert.deepEqual(loginOrder({ ...settings, google_login: true }, true), ["google", "github", "email", "sms"]);
});

test("CLI-123 the Google button opens the server's start address and every Google error has its text", () => {
  const source = readFileSync(new URL("../src/login.ts", import.meta.url), "utf8");
  assert.match(source, /href: "\/api\/auth\/google"/);
  for (const code of ["google_state", "google_denied", "google_no_email", "google_unavailable"]) {
    const key = loginErrorText(`?login_error=${code}`);
    assert.ok(key && key !== "failed", code);
    assert.notEqual(texts.fa[key], texts.en[key]);
  }
});

test("CLI-172 a click event is no login error, a real text key is", () => {
  assert.equal(loginErrorKey({ type: "click" }), null);
  assert.equal(loginErrorKey(undefined), null);
  assert.equal(loginErrorKey("not a key"), null);
  assert.equal(loginErrorKey("login"), "login");
});

test("CLI-172 no button hands its click event to the login screen", () => {
  for (const file of ["public.ts", "setupGuides.ts"]) {
    assert.doesNotMatch(readFileSync(new URL(`../src/${file}`, import.meta.url), "utf8"), /onclick: context\.enter\b(?!\()/, file);
  }
});
