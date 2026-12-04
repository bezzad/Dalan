import assert from "node:assert/strict";
import { test } from "node:test";
import { selectVisualCases } from "./visual-scope.mjs";

test("dashboard changes select only dashboard examples", () => {
  assert.deepEqual(selectVisualCases(["client/src/settings/preferences.ts", "client/src/admin.ts"]),
    ["admin-backup", "admin-users", "dashboard-apps", "dashboard-bots", "dashboard-preferences"]);
});

test("shared tokens select one representative per surface and docs select none", () => {
  assert.equal(selectVisualCases(["ui/tokens.css"]).length, 8);
  assert.deepEqual(selectVisualCases(["docs/UI.md", "src/Dalan.Host/Program.cs"]), []);
});

test("explicit area scopes shared CSS and multiple feature changes combine", () => {
  assert.deepEqual(selectVisualCases(["client/public/app.css"], "dashboard"),
    ["dashboard-apps", "dashboard-preferences", "admin-users", "dashboard-bots", "admin-backup"]);
  assert.deepEqual(selectVisualCases(["client/src/login.ts", "client/src/chat.ts"]),
    ["authorize", "chat", "chat-offline", "login"]);
  assert.throws(() => selectVisualCases([], "typo"), /Unknown UI area/);
});

test("public guide index is captured for public page edits and requested guide reviews", () => {
  assert.deepEqual(selectVisualCases(["client/src/public.ts"]),
    ["404", "about", "contact", "faq", "guide-index", "home", "privacy", "privacy-preferences"]);
  assert.ok(selectVisualCases([], "guides").includes("guide-index"));
});
