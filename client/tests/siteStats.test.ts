// Rules: CLI-113, CLI-114, CLI-115, ADM-23, ADM-25, ADM-26, ADM-27
// The client counts the pages it shows, with nothing personal; the admin overview shows the site's numbers by day.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { viewCounter, viewPath } from "../src/views.ts";
import { barPath, bars } from "../src/chart.ts";
import { funnelRows, pageShares, ranges, startRange, statCard, statKeys } from "../src/siteStats.ts";
import { texts } from "../src/i18n.ts";
import type { SiteStats } from "../src/api.ts";

const source = (file: string) => readFileSync(new URL(`../src/${file}`, import.meta.url), "utf8");

test("CLI-113 the path: lower case, no query, no trailing slash, ids as :id, unknown as /404", () => {
  assert.equal(viewPath("/Guide/"), "/guide");
  assert.equal(viewPath("/dashboard/admin/users/12"), "/dashboard/admin/users/:id");
  assert.equal(viewPath("/@MofidBot?start=1"), "/@mofidbot");
  assert.equal(viewPath("/nothing-here"), "/404");
  assert.equal(viewPath("/"), "/");
  assert.equal(viewPath("/faq#bots"), "/faq");
});

test("CLI-113 the same page drawn again is not sent again", () => {
  const sent: string[] = [];
  const count = viewCounter(path => sent.push(path));
  count("/guide");
  count("/guide");
  count("/Guide/");
  count("/faq");
  count("/guide");
  assert.deepEqual(sent, ["/guide", "/faq", "/guide"]);
});

test("CLI-113 a view goes with no cookie, does not wait, and never shows an error", () => {
  const views = source("views.ts");
  assert.match(views, /"\/api\/views"/);
  assert.match(views, /credentials: "omit"/);
  assert.match(views, /\.catch\(\(\) => \{\}\)/);
  // Every screen goes through show(), and show() counts it.
  assert.match(source("main.ts"), /replaceChildren\(element, toastRegion\(\), connection\.status\);\n\s+countView\(location\.pathname\);/);
});

const day = (date: string, values: Partial<SiteStats["totals"]> = {}) =>
  ({ day: date, views: 0, visitors: 0, users: 0, bots: 0, sites: 0, demos: 0, ...values });

const stats: SiteStats = {
  time_zone: "Asia/Tehran",
  today: "2026-11-28",
  days: [day("2026-11-26", { visitors: 4, users: 1 }), day("2026-11-27", { visitors: 2 }), day("2026-11-28", { visitors: 3, users: 2 })],
  totals: { ...day(""), day: null, visitors: 40, users: 9 },
  top_pages: [{ path: "/", views: 10 }, { path: "/guide", views: 5 }, { path: "/faq", views: 1 }],
};

test("CLI-114 a card: the range total big, today and all time", () => {
  assert.deepEqual(statCard(stats, "visitors"), { total: 9, today: 3, all: 40 });
  assert.deepEqual(statCard(stats, "users"), { total: 3, today: 2, all: 9 });
  assert.deepEqual(statKeys, ["visitors", "views", "users", "bots", "sites", "demos"]);
  assert.deepEqual(ranges, [7, 30, 90]);
  assert.equal(startRange, 30);
});

test("CLI-114 the bars: the tallest fills the box, a 2px gap, a 0 day is a 1px line on the base", () => {
  const shown = bars([0, 5, 10], 300, 100);
  assert.equal(shown.length, 3);
  assert.deepEqual(shown.map(bar => bar.height), [1, 50, 100]);
  assert.deepEqual(shown.map(bar => bar.y + bar.height), [100, 100, 100]);
  assert.equal(shown[1]!.x - (shown[0]!.x + shown[0]!.width), 2);
  // A tiny value still shows; rounded tops, square feet.
  assert.equal(bars([1, 1000], 100, 100)[0]!.height, 2);
  assert.match(barPath({ x: 0, y: 0, width: 20, height: 50 }), /^M0,50V4Q0,0 4,0H16Q20,0 20,4V50Z$/);
});

test("CLI-114 top pages: a bar of each page's share of the most visited", () => {
  assert.deepEqual(pageShares(stats.top_pages), [100, 50, 10]);
  assert.deepEqual(pageShares([]), []);
});

test("CLI-114 the overview shows the statistics, drawn with no library, in both languages", () => {
  assert.match(source("admin.ts"), /siteStatsSection\(app\.language, failed, app\.go\)/);
  assert.match(source("api.ts"), /`\/api\/admin\/stats\?days=\$\{days\}`/);
  const chart = source("chart.ts");
  assert.match(chart, /createElementNS\(ns, "svg"\)/);
  assert.doesNotMatch(chart + source("siteStats.ts"), /from "(?!\.\/)/);
  for (const key of ["siteStats", "statVisitors", "statViews", "statNewUsers", "statNewBots", "statNewSites", "statNewDemos", "statTodayAll", "topPages", "statsPrivacy"] as const) {
    assert.ok(texts.fa[key] && texts.en[key], key);
  }
  // CLI-114 a phone: two cards in a row at 360px.
  assert.match(readFileSync(new URL("../public/app.css", import.meta.url), "utf8"), /\.site-stats \.stats \{ grid-template-columns: repeat\(auto-fill, minmax\(140px, 1fr\)\); \}/);
});

test("CLI-115 funnel rows: the share of the joined users and the drop from the step before", () => {
  const rows = funnelRows([
    { step: "joined", users: 10 }, { step: "asked", users: 6 }, { step: "builder", users: 5 },
    { step: "made", users: 4 }, { step: "connected", users: 2 }, { step: "used", users: 1 },
  ]);
  assert.deepEqual(rows.map(row => row.share), [100, 60, 50, 40, 20, 10]);
  assert.deepEqual(rows.map(row => row.drop), [null, 40, 17, 20, 50, 50]);
  // No one joined: no division by zero.
  assert.deepEqual(funnelRows([{ step: "joined", users: 0 }, { step: "asked", users: 0 }]).map(row => [row.share, row.drop]), [[0, null], [0, 0]]);
});

test("CLI-115 a step (but the last) lists the users stuck there, each a link to their page", () => {
  const stats = source("siteStats.ts");
  assert.match(source("api.ts"), /`\/api\/admin\/funnel\?days=\$\{days\}\$\{step \? `&step=\$\{step\}` : ""\}`/);
  assert.match(stats, /index === rows\.length - 1 \? h\("div"/);
  assert.match(stats, /onclick: \(\) => showStuck\(row\.step\)/);
  assert.match(stats, /adminDetailPath\("users", user\.id\)/);
  for (const key of ["funnelTitle", "funnelHelp", "funnelStuck", "stepJoined", "stepAsked", "stepBuilder", "stepMade", "stepConnected", "stepUsed"] as const) {
    assert.ok(texts.fa[key] && texts.en[key], key);
  }
});
