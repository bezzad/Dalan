// Rules: CLI-39, CLI-140
// My apps is a list of headers; each app's details are on its own page (owner, 2026-11-30). The logic is pure; the
// screens are checked by their source.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { appPath } from "../src/appPage.ts";
import { texts } from "../src/i18n.ts";
import { pageFor } from "../src/pages.ts";
import { dashboardTarget, type SettingsUser } from "../src/settings/model.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");
const user: SettingsUser = { builder: "none", admin: false, has_phone: true, has_password: true, has_github: false, email: null };
const builder: SettingsUser = { ...user, builder: "approved" };

test("CLI-140 an app's page has its own address in the dashboard", () => {
  assert.equal(appPath("shop"), "/dashboard/apps/shop");
  assert.equal(pageFor("/dashboard/apps/shop", true), "dashboard");
  assert.equal(pageFor("/dashboard/apps/shop", false), "login");
  assert.deepEqual(dashboardTarget("/dashboard/apps/shop", "", builder, true), { section: "apps", path: "/dashboard/apps/shop", sub: "shop" });
  assert.deepEqual(dashboardTarget("/dashboard/apps/my-site2", "", builder, false), { section: "apps", path: "/dashboard/apps/my-site2", sub: "my-site2" });
  // CLI-23: someone who is not a builder sees My apps with the next step.
  assert.deepEqual(dashboardTarget("/dashboard/apps/shop", "", user, true), { section: "apps", path: "/dashboard/apps" });
  // A site name is a-z, 0-9 and "-" (SITE-01); anything else is no app's page.
  for (const path of ["/dashboard/apps/Shop", "/dashboard/apps/a_b", "/dashboard/apps/shop/x", "/dashboard/apps/-a"]) {
    assert.equal(dashboardTarget(path, "", builder, true).notFound, true, path);
  }
  assert.match(source("../src/settings/index.ts"), /if \(section === "apps"\) return sub \? appPageScreen\(app, sub\) : appsScreen\(app\);/);
});

test("CLI-39 My apps shows only the headers; the whole row opens the app's page", () => {
  const list = source("../src/apps.ts");
  // No Delete and no login switches on the list.
  for (const banned of ["deleteSite", "loginCard", "switchRow", "turnOnLogin", "setLoginMode", "\"delete\""]) {
    assert.ok(!list.includes(banned), `apps.ts has ${banned}`);
  }
  assert.match(list, /h\("ul", \{ class: "rows app-list" \}\)/);
  assert.match(list, /h\("a", \{\s*class: "line",\s*href: appPath\(site\.name\),/);
  assert.match(list, /app\.go\(appPath\(site\.name\)\)/);
  // A link holds no other link: the address is text in the row.
  assert.doesNotMatch(list, /h\("a", \{ class: "note"/);
});

test("CLI-140 the app's page: the app with its command, Login with Dalan for this app only, and Delete", () => {
  const page = source("../src/appPage.ts");
  assert.match(page, /api\.mySites\(\)/);
  assert.match(page, /httpCommand\(\[\{ port: 3000, name: site\.name \}\]\)/);
  // The login card is for one site, not a list of all sites.
  assert.match(page, /function loginCard\(site: Site, siteUrl: string, clients: LoginClient\[\]\)/);
  assert.doesNotMatch(page, /mine\.sites\.map/);
  // Delete asks first, then opens My apps.
  assert.match(page, /confirm\(t\("deleteSiteConfirm"\)/);
  assert.match(page, /await api\.deleteSite\(site\.id\);\n\s*toast\(t\("siteDeleted"\)\);\n\s*app\.go\(appsPath\);/);
  // Online or offline follows the agent while the page is open.
  assert.match(page, /setInterval\(/);
  // An unknown name says so, with a way back.
  assert.match(page, /t\("appMissing"\)/);
  assert.match(page, /t\("backToApps"\)/);
});

test("CLI-140 the new words exist in both languages", () => {
  for (const lang of ["fa", "en"] as const) {
    for (const key of ["appMissing", "backToApps", "deleteApp", "deleteAppNote", "appStartCommand"] as const) {
      assert.ok(texts[lang][key].length > 0, `${lang} ${key}`);
    }
    // Buttons end with no full stop (CLI-44).
    assert.doesNotMatch(texts[lang].backToApps, /[.。]$/);
  }
});
