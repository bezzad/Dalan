import assert from "node:assert/strict";
import { test } from "node:test";
import { selectVisualCases } from "./visual-scope.mjs";

test("login app changes include consent and ordinary dashboard changes stay scoped", () => {
  for (const screen of ["dashboard-apps", "dashboard-create-login", "dashboard-login-app", "authorize-app"])
    assert.ok(selectVisualCases(["client/src/loginApps.ts"]).includes(screen));
  assert.ok(selectVisualCases(["client/src/authorize.ts"]).includes("authorize-app"));
  assert.ok(selectVisualCases(["client/src/oauthCard.ts"]).includes("dashboard-login"));
  assert.deepEqual(selectVisualCases(["client/src/settings/preferences.ts", "client/src/admin.ts"]),
    ["admin-users", "dashboard-apps", "dashboard-preferences"]);
});

test("shared tokens select one representative per surface and docs select none", () => {
  assert.equal(selectVisualCases(["ui/tokens.css"]).length, 8);
  assert.deepEqual(selectVisualCases(["docs/UI.md", "src/Dalan.Host/Program.cs"]), []);
});

test("explicit area scopes shared CSS and multiple feature changes combine", () => {
  assert.deepEqual(selectVisualCases(["client/public/app.css"], "dashboard"),
    ["dashboard-apps", "dashboard-preferences", "admin-users"]);
  assert.deepEqual(selectVisualCases(["client/src/login.ts", "client/src/chat.ts"]),
    ["authorize", "chat", "chat-offline", "login"]);
  assert.throws(() => selectVisualCases([], "typo"), /Unknown UI area/);
});

test("public guide index is captured for public page edits and requested guide reviews", () => {
  assert.deepEqual(selectVisualCases(["client/src/public.ts"]), ["404", "guide-index", "home"]);
  assert.ok(selectVisualCases([], "guides").includes("guide-index"));
  assert.ok(selectVisualCases(["client/src/loginReference.ts"]).includes("login-guide"));
  assert.ok(selectVisualCases(["client/src/loginDocs.ts"]).includes("login-examples"));
  assert.ok(selectVisualCases(["client/public/built-with-dalan.json"]).includes("built"));
});


test("console changes include the component gallery and keep the affected area scoped", () => {
  const console = ["console-account", "console-active", "console-chat", "gallery-console-files", "console-network", "console-network-new", "console-sessions", "console-settings", "gallery-console"];
  assert.deepEqual(selectVisualCases(["agent/Dalan.Agent/Console/web/console-controls.css", "tests/client-e2e/console.spec.ts"]), console);
  assert.deepEqual(selectVisualCases([], "console"), console);
});
