// Rule: CLI-206
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { Language } from "../src/i18n.ts";
import { consoleOpenUrl, devicePageUrl, siteOpenUrl, wayBack, withLanguage } from "../src/siteLanguage.ts";

const source = (name: string) => readFileSync(new URL(`../src/${name}`, import.meta.url), "utf8");

test("CLI-206 a link to a passkey page has the language before the one-time token", () => {
  assert.equal(withLanguage("https://mypc.dalans.ir/.dalan/passkey/bot#t0k_-en", "fa"), "https://mypc.dalans.ir/.dalan/passkey/bot?lang=fa#t0k_-en");
  assert.equal(devicePageUrl("https://mypc.dalans.ir/", "en"), "https://mypc.dalans.ir/.dalan/passkey/device?lang=en");
  assert.equal(consoleOpenUrl("https://mypc.dalans.ir", "fa"), "https://mypc.dalans.ir/.dalan/passkey/open?lang=fa");
  assert.equal(consoleOpenUrl("https://mypc.dalans.ir/", "en"), "https://mypc.dalans.ir/.dalan/passkey/open?lang=en");
});

test("CLI-206 only a passkey site opens through Dalan's own path", () => {
  const url = "https://shop.dalans.ir";
  assert.equal(siteOpenUrl({ url, login_mode: "passkey" }, "fa"), `${url}/.dalan/passkey/open?lang=fa`);
  for (const login_mode of ["off", "dalan", undefined] as const) assert.equal(siteOpenUrl({ url, login_mode }, "fa"), url);
});

test("CLI-206 the way back from Dalan's login has only a chosen language, and only on Dalan's own callback", () => {
  const back = "https://mypc.dalans.ir/.dalan/callback?code=c&state=s";
  assert.equal(wayBack(back, "en"), `${back}&lang=en`);
  assert.equal(wayBack(back, null), back);
  for (const other of ["https://shop.example/callback?code=c&state=s", "myapp://login?code=c", "https://shop.example/x?u=/.dalan/callback"])
    assert.equal(wayBack(other, "en"), other);
});

test("CLI-206 the first language of the page is no choice", () => {
  const store = new Map<string, string>();
  const language = new Language({ lang: "", dir: "" }, { getItem: key => store.get(key) ?? null, setItem: (key, value) => void store.set(key, value) });
  assert.equal(language.current, "fa");
  assert.equal(language.chosen, null);
  language.toggle();
  assert.equal(language.chosen, "en");
});

test("CLI-206 every way to a passkey page goes through these helpers", () => {
  assert.match(source("consoleGuide.ts"), /openButton\(consoleOpenUrl\(site\.url, lang\)\)/);
  assert.match(source("consoleGuide.ts"), /openButton\(consoleOpenUrl\(have\.url, lang\)\)/);
  assert.match(source("chat.ts"), /header\.showConsole\(url && consoleOpenUrl\(url, app\.language\.current\)\)/);
  assert.match(source("botPasskey.ts"), /location\.assign\(withLanguage\(url, lang\)\)/);
  assert.match(source("authorize.ts"), /location\.assign\(wayBack\(redirect, app\.language\.chosen\)\)/);
  assert.match(source("setupGuides.ts"), /linkButton\(siteOpenUrl\(online, context\.lang\), online\.url/);
  assert.match(source("appPage.ts"), /linkButton\(siteOpenUrl\(site, app\.language\.current\), site\.url/);
});
