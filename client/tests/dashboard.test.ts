// Rules: CLI-187, CLI-81, CLI-82, CLI-83, CLI-92, CLI-118, CLI-177
// The dashboard: groups by role, addresses, the old addresses, "Not found" for admin pages; the admin overview and settings
// rows; the second factor in the app. The logic is pure; the screens are checked by their source.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts, type TextKey } from "../src/i18n.ts";
import { glyphs } from "../src/icon.ts";
import { dashboardRedirect, pageFor } from "../src/pages.ts";
import { settingGroups, settingMatches, settingName, type Setting } from "../src/panels.ts";
import { dashboardAddress, dashboardMenu, dashboardTarget, sectionPath, sections, type SettingsUser } from "../src/settings/model.ts";
import { isTotpStep, recoveryFile, totpTicketIn } from "../src/totp.ts";
import { ApiError } from "../src/caller.ts";
import { errorText } from "../src/app.ts";
import { mergeRefusal } from "../src/merge.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");
const user: SettingsUser = { builder: "none", admin: false, has_phone: true, has_password: true, has_github: false, email: null };
const builder: SettingsUser = { ...user, builder: "approved" };
const admin: SettingsUser = { ...user, admin: true };
const ids = (menu: ReturnType<typeof dashboardMenu>, group: string) => menu.find(entry => entry.group === group)?.sections.map(section => section.id);

test("CLI-81 a common user: Workspace with Chats, My bots and My apps, and Account; no Building or Admin group", () => {
  const menu = dashboardMenu(user);
  assert.deepEqual(menu.map(entry => entry.group), ["workspace", "account"]);
  assert.deepEqual(ids(menu, "workspace"), ["chats", "bots", "apps"]);
  assert.equal(ids(menu, "admin"), undefined);
  // A builder also has My bots and My apps, still no Admin group.
  assert.deepEqual(ids(dashboardMenu(builder), "workspace"), ["chats", "bots", "apps"]);
  assert.equal(ids(dashboardMenu(builder), "admin"), undefined);
});

test("CLI-81 an admin also has the Admin group with its nine items", () => {
  assert.deepEqual(ids(dashboardMenu(admin), "admin"),
    ["overview", "requests", "users", "adminBots", "messages", "adminSettings", "access", "audit", "backup"]);
  assert.deepEqual(sections.filter(section => section.group === "admin").map(section => sectionPath(section.id)), [
    "/dashboard/admin", "/dashboard/admin/requests", "/dashboard/admin/users", "/dashboard/admin/bots",
    "/dashboard/admin/messages", "/dashboard/admin/settings", "/dashboard/admin/access", "/dashboard/admin/audit", "/dashboard/admin/backup"]);
  assert.deepEqual(dashboardTarget("/dashboard/admin/settings", "", admin, true), { section: "adminSettings", path: "/dashboard/admin/settings" });
});

test("CLI-81 a typed admin address for a common user is Not found, with no admin data", () => {
  for (const who of [user, builder]) {
    assert.deepEqual(dashboardTarget("/dashboard/admin/settings", "", who, true), { section: null, path: "/dashboard/admin/settings", notFound: true });
    assert.deepEqual(dashboardTarget("/dashboard/admin", "", who, false), { section: null, path: "/dashboard/admin", notFound: true });
  }
  assert.equal(dashboardTarget("/dashboard/nothing", "", admin, true).notFound, true);
  // The page draws "Not found" and never asks the admin API for it.
  const page = source("../src/settings/index.ts");
  assert.match(page, /target\.notFound\n\s*\/\/[^\n]*\n\s*\? h\("section", \{ class: "page" \}, h\("h2", \{ class: "head" \}, t\("notFoundTitle"\)\)/);
});

test("CLI-81 the old addresses move into the dashboard, with their query", () => {
  const moves: [string, string][] = [
    ["/admin", "/dashboard/admin"], ["/bots", "/dashboard/bots"], ["/chats", "/dashboard/chats"], ["/apps", "/dashboard/apps"],
    ["/bots/new", "/dashboard/bots/new"], ["/bots/mofidbot", "/dashboard/bots/mofidbot"],
    ["/account", "/dashboard"], ["/account/security", "/dashboard/security"], ["/account/keys", "/dashboard/keys"],
  ];
  for (const [from, to] of moves) assert.equal(dashboardAddress(from), to, from);
  for (const other of ["/", "/@mofidbot", "/privacy", "/dashboard/chats", "/guide/bot"]) assert.equal(dashboardAddress(other), null, other);
  assert.equal(dashboardRedirect("/account/security", "?merge=1", ""), "/dashboard/security?merge=1");
  // A visitor at an old or new address is asked to log in; after it, the address moves.
  for (const path of ["/admin", "/dashboard", "/dashboard/admin/users", "/account/profile"]) assert.equal(pageFor(path, false), "login", path);
  for (const path of ["/dashboard", "/dashboard/chats", "/dashboard/bots/new"]) assert.equal(pageFor(path, true), "dashboard", path);
});

test("CLI-187 only a bot page keeps its passkey return through the dashboard move", () => {
  const hash = "#passkey=" + "a".repeat(43);
  assert.equal(dashboardRedirect("/bots/homebot", "?from=check", hash), "/dashboard/bots/homebot?from=check" + hash);
  assert.equal(dashboardRedirect("/bots/homebot", "", "#passkey=short"), "/dashboard/bots/homebot");
  assert.equal(dashboardRedirect("/bots/new", "", hash), "/dashboard/bots/new");
  assert.equal(dashboardRedirect("/account/security", "", hash), "/dashboard/security");
});

test("CLI-81 My bots inside the frame; a common user sees it with the next step (CLI-23)", () => {
  assert.deepEqual(dashboardTarget("/dashboard/bots/new", "", builder, true), { section: "bots", path: "/dashboard/bots/new", sub: "new" });
  assert.deepEqual(dashboardTarget("/dashboard/bots/mofidbot", "", builder, true), { section: "bots", path: "/dashboard/bots/mofidbot", sub: "mofidbot" });
  assert.deepEqual(dashboardTarget("/dashboard/bots", "", user, true), { section: "bots", path: "/dashboard/bots" });
  assert.deepEqual(dashboardTarget("/dashboard/apps", "", user, true), { section: "apps", path: "/dashboard/apps" });
  assert.deepEqual(dashboardTarget("/dashboard/bots/new", "", user, true), { section: "bots", path: "/dashboard/bots" });
  // A wide screen opens Chats; a phone the menu list.
  assert.deepEqual(dashboardTarget("/dashboard", "", user, true), { section: "chats", path: "/dashboard/chats" });
  assert.deepEqual(dashboardTarget("/dashboard", "", user, false), { section: null, path: "/dashboard" });
  // The chat with a bot stays full screen, outside the frame.
  assert.equal(pageFor("/@mofidbot", true), "chat");
});

test("CLI-81 the dashboard keeps a workspace screen's live updates", () => {
  const page = source("../src/settings/index.ts");
  assert.match(page, /return \{ \.\.\.inner, element \};/);
});

test("CLI-82 the overview cards link to their pages, requests count both kinds", () => {
  const admin = source("../src/admin.ts");
  assert.match(admin, /api\.adminOverview\(\)/);
  assert.match(admin, /card\(counts\.builder_requests \+ counts\.showcase_requests, "statRequests"/);
  for (const [field, section] of [["users", "users"], ["bots", "adminBots"], ["unread_messages", "messages"]] as const)
    assert.match(admin, new RegExp(`card\\(counts\\.${field}, "[a-zA-Z]+",[^\\n]*"${section}"\\)`), field);
  // Sites have no admin page: their card is not a link.
  assert.match(admin, /card\(counts\.sites_online, "statSites", "", null\)/);
});

test("CLI-118 Requests is one page: the showcase requests, then the builder requests only when there are any", () => {
  const page = source("../src/admin.ts");
  assert.match(page, /Promise\.all\(\[api\.showcaseRequests\(\), api\.builderRequests\(\)\]\)/);
  assert.match(page, /users\.length === 0 \? \[\] : \[h\("h2", \{\}, t\("builderRequests"\)\)/);
  assert.ok(!sections.some(section => (section.id as string) === "showcase"));
  // The old address of the showcase review opens Requests; for anyone else it stays "Not found".
  assert.deepEqual(dashboardTarget("/dashboard/admin/showcase", "", admin, true), { section: "requests", path: "/dashboard/admin/requests" });
  assert.equal(dashboardTarget("/dashboard/admin/showcase", "", user, true).notFound, true);
  for (const key of ["builderRequests", "adminRequestsHelp", "noShowcaseRequests"] as const) assert.notEqual(texts.fa[key], texts.en[key], key);
});

const described: Setting = {
  key: "Admin:AccessLogRetentionDays", value: "400", start: "400", changed: false, kind: "number", restart: false,
  group: "Admin", name: { fa: "مدت نگهداری ثبت ورودها", en: "Access log kept for" }, help: { en: "How long the logins are kept." },
  unit: "days", min: 30, max: 3650, risky: true,
};

test("CLI-83 a setting shows its name in the page language; one without a description shows its key", () => {
  assert.equal(settingName(described, "en"), "Access log kept for");
  assert.equal(settingName(described, "fa"), "مدت نگهداری ثبت ورودها");
  const bare: Setting = { key: "Relay:Something", value: "1", start: "1", changed: false, kind: "number", restart: false };
  assert.equal(settingName(bare, "en"), "Relay:Something");
});

test("CLI-83 the search keeps rows whose name, key or help has the words", () => {
  for (const words of ["log", "LOG", "retention", "نگهداری", "kept", ""]) assert.ok(settingMatches(described, words), words);
  assert.ok(!settingMatches(described, "sms"));
});

test("CLI-83 settings are grouped by service in a fixed order", () => {
  const make = (key: string, group?: string): Setting => ({ key, value: "", start: "", changed: false, kind: "text", restart: false, ...(group ? { group } : {}) });
  const groups = settingGroups([make("Admin:A", "Admin"), make("Sites:B", "Sites"), make("Identity:C", "Identity"), make("Relay:D")]);
  assert.deepEqual(groups.map(([name]) => name), ["Identity", "Relay", "Sites", "Admin"]);
});

test("CLI-83 a row: range, Changed with Reset, Needs restart, a primary Save only when changed, a risky question", () => {
  const admin = source("../src/admin.ts");
  assert.match(admin, /save\.classList\.toggle\("primary", changed\)/);
  assert.match(admin, /if \(setting\.risky && !await ask\(t, `\$\{t\("riskyConfirm"\)\}\\n\$\{setting\.value \|\| "—"\} → \$\{value\}`, "goOn", true\)\) return;/);
  assert.match(admin, /setting\.changed \? \[h\("span", \{ class: "badge off", title: setting\.start \}/);
  assert.match(admin, /setting\.restart \? \[h\("span", \{ class: "badge off" \}, t\("afterRestart"\)\)\]/);
  assert.match(admin, /api\.resetSetting\(setting\.key\)/);
});

test("CLI-92 a login that needs the code asks for it; GitHub comes back with ?totp=", () => {
  assert.equal(isTotpStep({ totp_required: true, ticket: "t" }), true);
  assert.equal(isTotpStep({ id: 1 } as never), false);
  assert.equal(totpTicketIn("?totp=abc"), "abc");
  assert.equal(totpTicketIn("?merge=1"), null);
  const login = source("../src/login.ts");
  assert.match(login, /if \(isTotpStep\(answer\)\) show\(totpStep\(answer\.ticket\)\);/);
  assert.match(login, /onLogin\(await api\.totpLogin\(ticket, latinDigits\(code\.value\.trim\(\)\), trust\.checked\)\)/);
  // Every login way goes through the step: SMS and email codes, password and the development login.
  for (const way of ["way.verify(", "api.passwordLogin(", "api.devLogin("]) assert.ok(login.includes(`loggedIn(await ${way}`), way);
  assert.match(source("../src/main.ts"), /if \(totpTicketIn\(location\.search\)\) return showLogin\(\);/);
});

test("CLI-92 the card: QR as SVG nodes (never HTML), recovery codes once with Copy and Download, no Turn off for an admin", () => {
  const card = source("../src/settings/totpCard.ts");
  assert.match(card, /new DOMParser\(\)\.parseFromString\(svg, "image\/svg\+xml"\)/);
  assert.doesNotMatch(card, /innerHTML/);
  assert.match(card, /on \? \(app\.user\.admin \? \[\] : \[off\]\) : \[start\]/);
  assert.match(card, /download: "dalan-recovery-codes\.txt"/);
  assert.equal(recoveryFile(["a1", "b2"], "Recovery codes"), "Recovery codes\n\na1\nb2\n");
  // In Login and security for a user with a password or an admin; the admin pages show only it until it is on (SEC-15).
  assert.match(source("../src/settings/security.ts"), /app\.user\.has_password \|\| app\.user\.admin \? \[secondFactor\] : \[\]/);
  assert.match(source("../src/settings/index.ts"), /app\.user\.totp \? adminPage\(app, section as AdminSection, target\.sub\) : h\("div", \{ class: "column" \},\n\s*h\("p", \{ class: "note" \}, t\("adminNeeds2fa"\)\), totpCard\(app\)\)/);
});

test("CLI-92 AUTH-44 trust this device: a checkbox off at first sent as trust, and the trusted devices in the card", () => {
  const login = source("../src/login.ts");
  assert.match(login, /const trust = h\("input", \{ id: "totp-trust", type: "checkbox" \}\);/);
  assert.match(login, /h\("label", \{ class: "check", for: "totp-trust" \}, trust, h\("span", \{\}, t\("totpTrust"\)\)\)/);
  const api = source("../src/api.ts");
  assert.match(api, /call<User>\("POST", "\/api\/auth\/totp", \{ ticket, code, trust \}\)/);
  assert.match(api, /"DELETE", "\/api\/account\/trusted-devices"\)/);
  const card = source("../src/settings/totpCard.ts");
  assert.match(card, /\.\.\.\(on \? \[trustedList\(app, failed\)\] : \[\]\)/);
  assert.match(card, /api\.forgetTrustedDevice\(device\.id\)/);
  assert.match(card, /if \(!await ask\(t, t\("trustedForgetAllConfirm"\), "trustedForgetAll"\)\) return;/);
  for (const key of ["totpTrust", "trustedTitle", "trustedHelp", "trustedNone", "trustedUntil", "trustedForget", "trustedForgetAll",
    "trustedForgetAllConfirm"] as TextKey[]) {
    assert.ok(texts.fa[key] && texts.en[key], key);
    assert.notEqual(texts.fa[key], texts.en[key], key);
  }
});

test("CLI-81 CLI-82 CLI-83 CLI-92 every new text in both languages, every menu icon drawn in the page", () => {
  const keys: TextKey[] = ["dashboard", "groupWorkspace", "groupAdmin", "adminNeeds2fa", "statUsers", "statBots", "statRequests", "statMessages",
    "statSites", "riskyConfirm", "settingSearch", "totpTitle", "totpHelp", "totpAdminHelp", "totpNote", "totpScan", "recoveryCodesTitle", "recoveryCodesNote",
    ...sections.flatMap(section => section.help ? [section.title, section.help] : [section.title])];
  for (const key of keys) {
    assert.ok(texts.fa[key] && texts.en[key], key);
    assert.notEqual(texts.fa[key], texts.en[key], key);
  }
  for (const section of sections) assert.ok(section.glyph in glyphs, section.glyph);
});

test("CLI-92 the new refusals have their own words: admin merge, admin without the code, TOTP on, out of range", () => {
  const codes: [string, TextKey][] = [["admin_merge", "adminMerge"], ["admin_needs_2fa", "adminNeeds2fa"], ["totp_on", "totpOn"],
    ["totp_not_allowed", "totpNotAllowed"], ["out_of_range", "outOfRange"], ["wrong_code", "wrongCode"]];
  for (const [code, key] of codes) {
    assert.equal(errorText(new ApiError(403, code)), key, code);
    assert.ok(texts.fa[key] && texts.en[key] && (texts.fa[key] as string) !== texts.en[key], key);
  }
  // SEC-15: a merge refused because both sides are admins says so, not "suspended".
  const t = (key: TextKey) => texts.en[key];
  const side = { name: "x", bots: 0, sites: 0, keys: 0, chats: 0 };
  assert.equal(mergeRefusal({ way: "phone", keep: "this", this: side, other: side, refusal: "admin" } as never, t), texts.en.adminMergeBoth);
});

test("CLI-177 a contact message from a user has a small button to the user's admin page", () => {
  const support = source("../src/support.ts");
  assert.match(support, /linkButton\(`\/dashboard\/admin\/users\/\$\{sender\.user_id\}`, `\$\{t\("userWord"\)\} #\$\{sender\.user_id\}`, \{ go: context\.go, small: true, glyph: "profile" \}\)/);
  assert.match(support, /supportReply\(id, admin, guest,/);
});
