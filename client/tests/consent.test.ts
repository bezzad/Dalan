// Rules: CLI-131, CLI-132
// The cookie pill and the privacy preferences page: the choice is kept, and the page lists only what Dalan really keeps.
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { test } from "node:test";
import { Consent, consentKey, preferencesPath, showsNotice } from "../src/consent.ts";
import { pageFor, privacyPrefs } from "../src/pages.ts";

const root = new URL("../../", import.meta.url);
const read = (path: string) => readFileSync(new URL(path, root), "utf8");
function files(dir: string, ending: string): string[] {
  return readdirSync(new URL(dir, root), { recursive: true, withFileTypes: true })
    .filter(entry => entry.isFile() && entry.name.endsWith(ending) && !entry.parentPath.includes("/obj") && !entry.parentPath.includes("/bin"))
    .map(entry => readFileSync(`${entry.parentPath}/${entry.name}`, "utf8"));
}

function memory() {
  const store = new Map<string, string>();
  return { store, getItem: (key: string) => store.get(key) ?? null, setItem: (key: string, value: string) => void store.set(key, value) };
}

test("CLI-131 the pill shows on every screen until a choice, but not in a bot's chat or on the preferences page", () => {
  for (const path of ["/", "/faq", "/privacy", "/guide/site", "/dashboard", "/dashboard/admin", "/oauth/authorize"]) {
    assert.equal(showsNotice(path, null), true, path);
    assert.equal(showsNotice(path, "required"), false, path);
    assert.equal(showsNotice(path, "all"), false, path);
  }
  assert.equal(showsNotice("/@shop_bot", null), false);
  assert.equal(showsNotice(preferencesPath, null), false);
});

test("CLI-131 Reject and Accept are kept on this browser", () => {
  const storage = memory();
  assert.equal(new Consent(storage).choice, null);
  new Consent(storage).choose("required");
  assert.equal(storage.store.get(consentKey), "required");
  assert.equal(new Consent(storage).choice, "required");
  new Consent(storage).choose("all");
  assert.equal(new Consent(storage).choice, "all");
  storage.store.set(consentKey, "maybe");
  assert.equal(new Consent(storage).choice, null);
});

test("CLI-131 a browser that keeps nothing hides the pill for this page load only", () => {
  const broken = { getItem: () => { throw new Error("private"); }, setItem: () => { throw new Error("private"); } };
  const consent = new Consent(broken);
  assert.equal(consent.choice, null);
  consent.choose("all");
  assert.equal(consent.choice, "all");
  assert.equal(new Consent(broken).choice, null);
});

test("CLI-131 every screen change adds the pill while no choice is kept", () => {
  const main = read("client/src/main.ts");
  assert.match(main, /if \(showsNotice\(location\.pathname, consent\.choice\)\) document\.body\.append\(cookieNotice\(/);
});

test("CLI-132 the address opens the page, logged in or not, and the server serves it", () => {
  assert.equal(pageFor("/privacy-preferences", false), "privacyPreferences");
  assert.equal(pageFor("/privacy-preferences", true), "privacyPreferences");
  assert.match(read("src/Dalan.Host/ClientApp.cs"), /"\/privacy-preferences"/);
});

test("CLI-132 the footer links the page", () => {
  assert.match(read("client/src/public.ts"), /link\(preferencesPath, privacyPrefs\[lang\]\.settings\)/);
});

test("CLI-132 both languages list the same items", () => {
  const names = (lang: "fa" | "en") => privacyPrefs[lang].items.map(item => item.keeps.map(keep => keep.name));
  assert.deepEqual(names("fa"), names("en"));
});

const listed = privacyPrefs.en.items.flatMap(item => item.keeps.map(keep => keep.name));
const server = [...files("src/Identity/", ".cs"), ...files("src/Relay/", ".cs")].join("\n");
const client = files("client/src/", ".ts").join("\n");

test("CLI-132 every listed cookie and key is one the code really sets", () => {
  for (const name of listed) {
    if (name.startsWith("__Host-")) assert.ok(server.includes(`"${name}"`), `${name} is not a cookie of the server`);
    // SITE-75: set on a site's host by the passkey pages.
    else if (name === "__Secure-dalan_lang") assert.match(read("src/Sites/Dalan.Sites/Passkeys/PageLanguage.cs"), /CookiePrefix = "__Secure-dalan_";\s+public const string Cookie = CookiePrefix \+ "lang"/);
    else if (name === "dalan.support.*") assert.match(read("src/Admin/Dalan.Admin/Contact/SupportGuestAccess.cs"), /"dalan\.support\.\{IdText\(id\)\}"/);
    else if (name === "Cache") assert.match(read("client/public/sw.js"), /caches\.open\(/);
    else assert.ok(client.includes(`"${name.replace("*", "")}"`), `${name} is not a key of the client`);
  }
});

test("CLI-132 every cookie of dalanet.ir and every key of the client is listed", () => {
  const cookies = [...server.matchAll(/"(__Host-dalan_[a-z_]+)"/g)].map(match => match[1]!);
  const keys = [...client.matchAll(/(?:Key|prefix) = "(dalan\.[a-z]+\.?)"/g)].map(match => match[1]!.endsWith(".") ? `${match[1]}*` : match[1]!);
  assert.ok(cookies.length >= 5 && keys.length >= 6, "the names were not found");
  for (const name of [...cookies, ...keys]) assert.ok(listed.includes(name), `${name} is not on the page`);
});

test("CLI-132 no analytics, advertising or tracking item is listed; the optional group says there is none", () => {
  for (const lang of ["fa", "en"] as const) {
    const words = privacyPrefs[lang];
    assert.equal(words.items.length, 3);
    for (const item of words.items) assert.doesNotMatch(`${item.title} ${item.text}`, /analytic|advert|track|تحلیل|تبلیغ|ردیابی/i);
  }
  assert.match(privacyPrefs.en.noneText, /no analytics, advertising or tracking cookies/);
});
