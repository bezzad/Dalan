// Rules: CLI-108
// Delete a chat from the Chats list. The screen is checked by its source; the texts in both languages.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");

test("CLI-108 each row has Delete chat, which asks first, calls REL-58 and loads the list again", () => {
  const bots = source("../src/bots.ts");
  assert.match(bots, /title: t\("deleteChat"\), "aria-label": t\("deleteChat"\), onclick: \(\) => remove\(bot\)/);
  assert.match(bots, /if \(!await ask\(t, t\("deleteChatConfirm"\)/);
  assert.match(bots, /await api\.deleteChat\(bot\.id\);\s+toast\(t\("chatDeleted"\)\);\s+load\(\);/);
  assert.match(source("../src/api.ts"), /deleteChat: \(botId: number\) => call<\{ deleted: boolean \}>\("DELETE", `\/api\/bots\/\$\{botId\}\/chat`\)/);
});

test("CLI-108 the texts exist in English and Persian", () => {
  for (const language of Object.values(texts)) {
    for (const key of ["deleteChat", "deleteChatConfirm", "chatDeleted"] as const) assert.ok(language[key]);
    assert.ok(language.deleteChatConfirm.includes("{name}"));
  }
});
