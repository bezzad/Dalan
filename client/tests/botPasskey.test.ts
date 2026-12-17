// Rules: CLI-187, CLI-188, CLI-189
import assert from "node:assert/strict";
import { test } from "node:test";
import { codeIn, keepPending, passkeyLock, takePending, type PendingStore } from "../src/botPasskey.ts";
import { texts } from "../src/i18n.ts";

function memory(): PendingStore {
  const values = new Map<string, string>();
  return {
    getItem: key => values.get(key) ?? null,
    setItem: (key, value) => void values.set(key, value),
    removeItem: key => void values.delete(key),
  };
}

test("CLI-188 only a code of the check's shape is taken from the address", () => {
  const code = "a".repeat(43);
  assert.equal(codeIn(`#passkey=${code}`), code);
  assert.equal(codeIn("#passkey=short"), null);
  assert.equal(codeIn(`#passkey=${code}&next=//evil.example`), null);
  assert.equal(codeIn(`#other=${code}`), null);
  assert.equal(codeIn(""), null);
});

test("CLI-187 the Passkey switch is locked on a public bot first, then with no console site", () => {
  assert.equal(passkeyLock({ private: false, passkey: false, passkey_site: null }), "public");
  assert.equal(passkeyLock({ private: false, passkey: false, passkey_site: "homepc" }), "public");
  assert.equal(passkeyLock({ private: true, passkey: false, passkey_site: null }), "noSite");
  assert.equal(passkeyLock({ private: true, passkey: false, passkey_site: "homepc" }), null);
  assert.equal(passkeyLock({ private: true, passkey: true, passkey_site: null }), null, "on, it can always be turned off");
});

test("CLI-187 what the page asked for comes back once, and only for the same bot", () => {
  const store = memory();
  keepPending(store, 7, "on");
  assert.equal(takePending(store, 8), null);
  keepPending(store, 7, "off");
  assert.equal(takePending(store, 7), "off");
  assert.equal(takePending(store, 7), null);
  store.setItem("dalan.botPasskey", "{\"bot\":7,\"action\":\"delete\"}");
  assert.equal(takePending(store, 7), null);
  store.setItem("dalan.botPasskey", "not json");
  assert.equal(takePending(store, 7), null);
});

test("CLI-187 CLI-188 CLI-189 every text is in both languages, with no full stop on buttons and titles", () => {
  for (const key of ["botPasskeySwitch", "botPasskeyNote", "passkeyNoSite", "passkeyMakePrivate", "passkeyGuide", "passkeyOffConfirm", "passkeyPublicConfirm",
    "botPasskeyOn", "botPasskeyOff", "passkeyLost", "passkeyRecoveryLabel", "passkeyRecoveryNote", "passkeyLocked", "passkeyCheckButton",
    "passkeyBadCode"] as const) {
    assert.ok(texts.fa[key].length > 0 && texts.en[key].length > 0, key);
  }
  for (const key of ["botPasskeySwitch", "passkeyGuide", "passkeyLost", "passkeyCheckButton"] as const) {
    assert.ok(!texts.fa[key].endsWith(".") && !texts.en[key].endsWith("."), key);
  }
});
