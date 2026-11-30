// Rules: CLI-96, CLI-127
// The bell: the unread badge, which links a notice may open, which notice the panel marks read, and where it sits.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { badgeText, inboxPath, nextBefore, noticeLink, unreadIds } from "../src/inbox.ts";
import { inboxQuery } from "../src/api.ts";
import { newestId } from "../src/settings/inbox.ts";
import { dashboardTarget, sectionPath, type SettingsUser } from "../src/settings/model.ts";
import { texts } from "../src/i18n.ts";
import type { Notice } from "../src/api.ts";

const source = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");

test("CLI-96 the badge shows the unread count, none at 0", () => {
  assert.equal(badgeText(0), "");
  assert.equal(badgeText(2), "2");
  assert.equal(badgeText(99), "99");
  assert.equal(badgeText(150), "99+");
});

test("CLI-96 a notice opens only a path of this site", () => {
  assert.equal(noticeLink("/dashboard/admin/users/7"), "/dashboard/admin/users/7");
  assert.equal(noticeLink(null), null);
  assert.equal(noticeLink(""), null);
  assert.equal(noticeLink("//evil.example/x"), null);
  assert.equal(noticeLink("https://evil.example/x"), null);
  assert.equal(noticeLink("/\\evil.example"), null);
  assert.equal(noticeLink("javascript:alert(1)"), null);
});

test("CLI-96 the panel marks only the unread ones it showed; More asks before the oldest shown", () => {
  const notices: Notice[] = [
    { id: 9, title: "a", text: "", link: null, at: "2026-11-27T10:00:00Z", read: false },
    { id: 4, title: "b", text: "", link: null, at: "2026-11-26T10:00:00Z", read: true },
  ];

  assert.deepEqual(unreadIds(notices), [9]);
  assert.deepEqual(unreadIds([]), []);
  assert.equal(newestId(notices), 9);
  assert.equal(newestId([]), null);
  assert.equal(nextBefore(notices), 4);
  assert.equal(nextBefore([]), null);
});

test("CLI-96 the bell is in the header of every signed-in page, and refreshes on each screen change", () => {
  const main = source("../src/main.ts");
  // The site header tools and the chat header both get it.
  assert.match(main, /function tools\(\)[\s\S]*?bell\(/);
  assert.match(main, /chatScreen\(app, username, \[[^\]]*bell\(/);
  // Only a signed-in user has one.
  assert.match(main, /function bell\(\)[\s\S]*?if \(!app\)/);
  const inbox = source("../src/inbox.ts");
  assert.match(inbox, /api\.inbox\(/);
  // CLI-96: the bell lists only unread notices and marks only the shown ones, so a read one never comes back there.
  assert.match(inbox, /api\.inbox\(undefined, true\)/);
  assert.match(inbox, /api\.inbox\(before, true\)/);
  assert.match(inbox, /api\.markNotices\(ids, true\)/);
  assert.doesNotMatch(inbox, /api\.readInbox\(/);
  assert.match(inbox, /inboxPath/);
  assert.match(inbox, /"aria-label"/);
});

test("CLI-96 the texts, the style and the design page", () => {
  for (const lang of ["fa", "en"] as const) {
    for (const key of ["inbox", "inboxEmpty", "inboxEmptyNote", "more"] as const) assert.ok(texts[lang][key], `${lang}.${key}`);
  }
  const css = source("../public/app.css");
  assert.match(css, /\.menu\.bell /);
  assert.match(css, /\.bell-count/);
  assert.match(source("../../docs/UI.md"), /Bell \(CLI-96\)/);
});

test("CLI-96 the bell asks only for unread notices", () => {
  assert.equal(inboxQuery(undefined, true), "?unread=true");
  assert.equal(inboxQuery(12, true), "?before=12&unread=true");
  assert.equal(inboxQuery(12, false), "?before=12");
  assert.equal(inboxQuery(undefined, false), "");
});

test("CLI-127 the inbox page is in the Account group at /dashboard/inbox", () => {
  const user: SettingsUser = { builder: "none", admin: false, has_phone: true, has_password: true, has_github: false, email: null };
  assert.equal(sectionPath("inbox"), inboxPath);
  assert.deepEqual(dashboardTarget(inboxPath, "", user, true), { section: "inbox", path: inboxPath });
});

test("CLI-127 the page: read and unread, delete, mark all read, clear all with a confirm, and the bells refresh", () => {
  const page = source("../src/settings/inbox.ts");
  assert.match(page, /api\.inbox\(before\)/);
  assert.match(page, /api\.markNotices\(\[notice\.id\], read\)/);
  assert.match(page, /api\.deleteNotice\(notice\.id\)/);
  assert.match(page, /api\.readInbox\(upTo\)/);
  assert.match(page, /!await ask\(t, t\("clearInboxConfirm"\), "clearInbox", true\)[\s\S]*?api\.clearInbox\(upTo\)/);
  assert.match(page, /"markUnread" : "markRead"/);
  assert.match(page, /dispatchEvent\(new Event\(inboxChanged\)\)/);
  assert.match(source("../src/inbox.ts"), /addEventListener\(inboxChanged/);
  const css = source("../public/app.css");
  assert.match(css, /\.inbox \.notices \.unread \.title \{ font-weight: 700; \}/);
  for (const lang of ["fa", "en"] as const) {
    for (const key of ["inboxPage", "inboxPageHelp", "inboxAll", "inboxNoUnread", "markRead", "markUnread", "markAllRead", "clearInbox", "clearInboxConfirm"] as const)
      assert.ok(texts[lang][key], `${lang}.${key}`);
  }
  assert.match(source("../../docs/PAGES.md"), /`\/dashboard\/inbox`/);
  assert.match(source("../../docs/UI.md"), /Inbox page \(CLI-127\)/);
});
