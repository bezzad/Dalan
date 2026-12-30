import assert from "node:assert/strict";
import { test } from "node:test";
import { selectVisualCases } from "./visual-scope.mjs";

test("login app changes include consent and ordinary dashboard changes stay scoped", () => {
  for (const screen of ["dashboard-apps", "dashboard-create-login", "dashboard-login-app", "authorize-app"])
    assert.ok(selectVisualCases(["client/src/loginApps.ts"]).includes(screen));
  assert.ok(selectVisualCases(["client/src/authorize.ts"]).includes("authorize-app"));
  assert.ok(selectVisualCases(["client/src/oauthCard.ts"]).includes("dashboard-login"));
  for (const screen of ["admin-showcase", "admin-showcase-form", "admin-showcase-pictures"])
    assert.ok(selectVisualCases(["client/src/adminShowcase.ts"]).includes(screen));
  assert.deepEqual(selectVisualCases(["client/src/settings/preferences.ts", "client/src/admin.ts"]),
    ["admin-settings", "admin-settings-chips", "admin-settings-topic", "admin-users", "dashboard-apps", "dashboard-preferences"]);
});

test("shared tokens select one representative per surface and docs select none", () => {
  assert.equal(selectVisualCases(["ui/tokens.css"]).length, 8);
  assert.deepEqual(selectVisualCases(["docs/UI.md", "src/Dalan.Host/Program.cs"]), []);
});

test("explicit area scopes shared CSS and multiple feature changes combine", () => {
  assert.deepEqual(selectVisualCases(["client/public/app.css"], "dashboard"),
    ["dashboard-apps", "dashboard-preferences", "admin-users", "admin-settings", "admin-settings-topic", "admin-settings-chips"]);
  assert.deepEqual(selectVisualCases(["client/src/login.ts", "client/src/chat.ts"]),
    ["authorize", "chat", "chat-clear", "chat-cleared", "chat-delete", "chat-details", "chat-icons", "chat-menu", "chat-offline", "login"]);
  assert.throws(() => selectVisualCases([], "typo"), /Unknown UI area/);
});

test("public guide index is captured for public page edits and requested guide reviews", () => {
  assert.deepEqual(selectVisualCases(["client/src/public.ts"]), ["404", "console-product", "console-product-case", "console-product-home",
    "console-product-home-part", "console-product-showcase", "console-product-story", "guide-index", "home"]);
  assert.ok(selectVisualCases(["client/src/consolePage.ts"]).includes("console-product-story"));
  assert.ok(selectVisualCases(["client/public/console-shots/chat-en-dark.webp"]).includes("console-product"));
  assert.ok(selectVisualCases([], "guides").includes("guide-index"));
  assert.ok(selectVisualCases(["client/src/loginReference.ts"]).includes("login-guide"));
  assert.ok(selectVisualCases(["client/src/loginDocs.ts"]).includes("login-examples"));
  assert.ok(selectVisualCases(["client/public/built-with-dalan.json"]).includes("built"));
});


test("shared translations and public copy include the affected website screens", () => {
  const screens = selectVisualCases(["client/src/i18n.ts", "client/src/pages.ts"]);
  for (const name of ["about", "contact", "privacy", "privacy-preferences", "faq", "changelog", "chat-offline",
    "support-widget", "admin-users", "dashboard-preferences", "authorize", "login-guide", "gallery"])
    assert.ok(screens.includes(name), name);
});

test("console changes include the component gallery and keep the affected area scoped", () => {
  const console = ["console-account", "console-active", "console-attach", "console-chat", "console-network", "console-network-new", "console-sessions", "console-settings", "gallery-console", "gallery-console-attach", "gallery-console-files"];
  assert.deepEqual(selectVisualCases(["agent/Dalan.Agent/Console/web/console-controls.css", "tests/client-e2e/console.spec.ts"]), console);
  assert.deepEqual(selectVisualCases(["agent/Dalan.Agent/Console/ui/tokens.css"]), console);
  assert.deepEqual(selectVisualCases([], "console"), console);
});
