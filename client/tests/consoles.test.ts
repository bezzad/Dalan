// Rules: CLI-181, CLI-182, CLI-183
// My consoles in the user menu only with a console, its page; the guide's step "Add a new device"; the console card of My bots.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { consoleSitesOf, devicePageUrl, passkeyLinkCommand } from "../src/consoleGuide.ts";
import { texts } from "../src/i18n.ts";
import { pageFor } from "../src/pages.ts";
import { dashboardAddress, dashboardMenu, dashboardTarget, sectionPath, type SettingsUser } from "../src/settings/model.ts";
import { userMenuGroups } from "../src/settings/model.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");
const builder: SettingsUser = { builder: "approved", admin: false, has_phone: true, has_password: true, has_github: false, email: null };
const site = (name: string, login_mode: "off" | "passkey", locked?: boolean) => ({ id: 1, name, url: `https://${name}.x`, online: true, login_mode, locked });

test("CLI-181 the user menu has My consoles after My apps only for a user who has a console", () => {
  assert.deepEqual(userMenuGroups({ admin: false })[0]!.map(item => item.id), ["myBots", "chats", "myApps"]);
  const withConsole = userMenuGroups({ admin: false }, true)[0]!;
  assert.deepEqual(withConsole.map(item => item.id), ["myBots", "chats", "myApps", "myConsoles"]);
  assert.deepEqual(withConsole.map(item => [item.glyph, item.path]).at(-1), ["terminal", "/dashboard/consoles"]);
  // The side menu of the dashboard too.
  const workspace = (has: boolean) => dashboardMenu(builder, has).find(entry => entry.group === "workspace")!.sections.map(section => section.id);
  assert.deepEqual(workspace(false), ["chats", "bots", "apps"]);
  assert.deepEqual(workspace(true), ["chats", "bots", "apps", "consoles"]);
  // main.ts asks the server and draws the menu again when the answer changes.
  const main = source("../src/main.ts");
  assert.match(main, /userMenuGroups\(current\.user, knownConsole\(current\.user\)\)/);
  assert.match(main, /if \(menu\.open\) checkConsole\(current\.user, redraw\)/);
});

test("CLI-181 /consoles is My consoles in the dashboard, for a logged-in user", () => {
  assert.equal(sectionPath("consoles"), "/dashboard/consoles");
  assert.equal(dashboardAddress("/consoles"), "/dashboard/consoles");
  assert.equal(pageFor("/consoles", false), "login");
  assert.deepEqual(dashboardTarget("/dashboard/consoles", "", builder, true), { section: "consoles", path: "/dashboard/consoles" });
});

test("CLI-181 a console is a site in mode passkey; Add a device opens its device page; an unlocked one shows the setup command", () => {
  assert.deepEqual(consoleSitesOf(null), []);
  const mine = { domain: "x", scheme: "https", tunnel_url: "", sites: [site("blog", "off"), site("terminal", "passkey", false), site("shell", "passkey", true)] };
  assert.deepEqual(consoleSitesOf(mine).map(each => each.name), ["terminal", "shell"]);
  assert.equal(devicePageUrl("https://terminal.x"), "https://terminal.x/.dalan/passkey/device");
  const page = source("../src/consoles.ts");
  assert.match(page, /openButton\(t\("consoleOpen"\), site\.url, true, "terminal"\)/);
  assert.match(page, /openButton\(t\("addDevice"\), devicePageUrl\(site\.url\), false, "plus"\)/);
  assert.match(page, /window\.open\(url, "_blank", "noopener"\)/);
  assert.match(page, /site\.locked === false/);
  assert.match(page, /consoleSetupCommand\(site\.name\)/);
  for (const key of ["myConsoles", "addDevice", "addDeviceNote", "consoleNotLocked", "consolesEmptyTitle", "installConsole"] as const) {
    assert.ok(texts.fa[key].length > 0 && texts.en[key].length > 0, key);
  }
});

test("CLI-182 the console guide ends with Add a new device: Settings > Add a device, or dalan passkey link with sudo", () => {
  const guide = source("../src/consoleGuide.ts");
  const open = guide.indexOf('t("consoleStepOpen")');
  const device = guide.indexOf('t("consoleStepDevice")');
  assert.ok(open > 0 && device > open, "the new step comes after Open the console");
  assert.match(guide, /command\(passkeyLinkCommand, t\)/);
  assert.equal(passkeyLinkCommand, "dalan passkey link");
  for (const lang of ["fa", "en"] as const) {
    assert.ok(texts[lang].consoleStepDevice.length > 0, lang);
    assert.match(texts[lang].consoleDeviceNote, lang === "fa" ? /افزودن دستگاه/ : /Add a device/);
    assert.match(texts[lang].consoleDeviceSudoNote, /sudo/);
  }
});

test("CLI-183 My bots shows a builder with no console the console card and Install console", () => {
  const builderPage = source("../src/builder.ts");
  assert.match(builderPage, /if \(consoleSiteOf\(mine\)\) return;/);
  assert.match(builderPage, /t\("consoleCardText"\)/);
  assert.match(builderPage, /app\.go\(consoleGuidePath\)/);
  assert.match(builderPage, /t\("installConsole"\)/);
  for (const lang of ["fa", "en"] as const) assert.match(texts[lang].consoleCardText, /passkey/);
});

test("CLI-195 CLI-196 My consoles: the lock command is under its sentence in a note box, the state is a badge, the help is said once", () => {
  const page = source("../src/consoles.ts");
  assert.match(page, /class: "note-box console-lock"/);
  assert.doesNotMatch(page, /class: "waiting"/);
  assert.match(page, /h\("p", \{\}, t\("consoleNotLocked"\)\), command\(consoleSetupCommand\(site\.name\), t\)/);
  assert.match(page, /"badge ok" : "badge off"/);
  assert.doesNotMatch(page, /site-state/);
  assert.equal(page.match(/t\("addDeviceNote"\)/g)?.length, 1, "the help is said once, not in each row");
  const css = source("../public/app.css");
  assert.match(css, /\.note-box \{[^}]*flex-direction: column/);
  assert.match(css, /\.note-box \.command-line \{ width: 100%; \}/);
});
