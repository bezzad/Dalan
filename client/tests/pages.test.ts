// Rules: CLI-26, CLI-27, CLI-28, CLI-29, CLI-30, CLI-37, CLI-56, CLI-126
import assert from "node:assert/strict";
import { existsSync, mkdirSync, mkdtempSync, renameSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { test } from "node:test";
import { fileURLToPath } from "node:url";
import { about, botPageUsername, categoryName, closing, faqItems, hero, initial, labels, landing, offers, products, security, pageFor, privacyPoints, readyPrompt, showcaseStateName, tryNow, type OfferGroup, type PublicNumbers } from "../src/pages.ts";
import { texts } from "../src/i18n.ts";

const numbers: PublicNumbers = { history_messages: 200, history_days: 30, access_log_days: 180, file_days: 30, update_expiry_seconds: 60,
  site_url: "https://dalanet.ir", bot_api_url: "https://api.dalanet.ir", contact_max_length: 2000 };
const persian = (value: number) => new Intl.NumberFormat("fa-IR").format(value);
const english = (value: number) => String(value);

test("CLI-26 the landing page has the three messages in order and never says tunnel", () => {
  assert.match(landing.en[0]!.title, /own computer/);
  assert.match(landing.en[1]!.title, /verified by email or SMS/);
  assert.match(landing.en[2]!.title, /outside links are down/);
  assert.match(landing.fa[2]!.title, /قطعی اینترنت بین‌الملل/);
  assert.equal(landing.fa.length, 3);
  for (const message of [...landing.fa, ...landing.en]) {
    assert.doesNotMatch(message.title + message.text, /tunnel|تونل/i);
  }
});

test("CLI-26 the bot card shows users, Dalan and your computer at home", () => {
  const [en, fa] = [products.en[0]!, products.fa[0]!];
  assert.match(en.from, /users/i);
  assert.match(en.frame, /your computer/i);
  assert.match(fa.frame, /کامپیوتر شما/);
  // The traffic splits in two below Dalan, like two bots on one computer.
  for (const product of [...products.en, ...products.fa]) assert.equal(product.branches.length, 2);
});

test("CLI-26 the bot card says a Telegram bot moves with no code change, only the address", () => {
  const [en, fa] = [products.en[0]!.text, products.fa[0]!.text];
  assert.match(en, /Telegram/);
  assert.match(en, /no code change/);
  assert.match(en, /server address/);
  assert.match(fa, /تلگرام/);
  assert.match(fa, /بدون تغییر در کد/);
  assert.match(fa, /آدرس سرور/);
});

test("CLI-26 three products, all built: bots and sites open their guide, the console its page", () => {
  for (const lang of ["fa", "en"] as const) {
    assert.deepEqual(products[lang].map(product => product.soon), [false, false, false]);
    assert.deepEqual(products[lang].map(product => product.href), ["/guide/bot", "/guide/site", "/console"]);
    assert.ok(security[lang].length >= 6);
    assert.doesNotMatch(JSON.stringify([products[lang], security[lang]]), /tunnel|تونل/i);
  }
});

test("CLI-37 what you get: three ready groups, then sites and gateway with its built items ready", () => {
  for (const lang of ["fa", "en"] as const) {
    const groups = offers[lang];
    assert.equal(groups.length, 4);
    for (const group of groups.slice(0, 3)) {
      assert.ok(group.items.length >= 3, group.title);
      assert.ok(group.items.every(item => !item.soon), group.title);
    }
    assert.match(groups[0]!.items[0]!.text, /Bot API/);
  }
  assert.match(offers.en[3]!.title, /Sites/);
  const ready = (lang: "fa" | "en") => offers[lang][3]!.items.filter(item => !item.soon).map(item => item.text);
  for (const [lang, words] of [["en", [/fixed Dalan address/, /own domain/, /preview links/i, /MCP/]],
    ["fa", [/آدرس ثابت/, /دامنه‌ی اختصاصی/, /پیش‌نمایش/, /MCP/]]] as const) {
    assert.equal(ready(lang).length, words.length, ready(lang).join(" | "));
    words.forEach((word, i) => assert.match(ready(lang)[i]!, word));
  }
});

/** CLI-37: what is wrong with the soon items: each must name an open change (a folder of `changes`, not archived), the same in both languages. */
function soonProblems(groups: Record<"fa" | "en", OfferGroup[]>, changes: string): string[] {
  const items = (lang: "fa" | "en") => groups[lang].flatMap(group => group.items);
  const problems: string[] = [];
  items("en").forEach((item, i) => {
    const other = items("fa")[i];
    if (item.soon !== other?.soon) problems.push(`"${item.text}": en says ${item.soon}, fa says ${other?.soon}`);
  });
  if (items("en").length !== items("fa").length) problems.push("the two languages have a different number of items");
  for (const item of [...items("en"), ...items("fa")]) {
    if (item.soon === undefined) continue;
    if (!/^[a-z0-9][a-z0-9-]*$/.test(item.soon) || item.soon === "archive" || !existsSync(join(changes, item.soon, "proposal.md"))) {
      problems.push(`"${item.text}" is soon, but openspec/changes/${item.soon} is missing or archived: move the item to ready, or name an open change`);
    }
  }
  return problems;
}

test("CLI-37 every soon item names an open OpenSpec change, the same in both languages", () => {
  assert.deepEqual(soonProblems(offers, fileURLToPath(new URL("../../openspec/changes", import.meta.url))), []);
});

test("CLI-37 a soon item fails when its change is archived, missing or not the same in both languages", () => {
  const changes = mkdtempSync(join(tmpdir(), "dalan-soon-"));
  try {
    const add = (folder: string) => {
      mkdirSync(join(changes, folder), { recursive: true });
      writeFileSync(join(changes, folder, "proposal.md"), "");
    };
    const group = (soon?: string): OfferGroup[] => [{ title: "", text: "", items: [soon === undefined ? { text: "Item" } : { text: "Item", soon }] }];
    add("m1-open");
    add("m3-other");
    add("archive/2026-12-22-m2-done");
    assert.deepEqual(soonProblems({ fa: group("m1-open"), en: group("m1-open") }, changes), []);
    assert.deepEqual(soonProblems({ fa: group(), en: group() }, changes), []);
    for (const gone of ["m2-done", "archive/2026-12-22-m2-done", "archive", "m9-missing", ""]) {
      assert.match(soonProblems({ fa: group(gone), en: group(gone) }, changes).join(), /missing or archived/, gone);
    }
    assert.match(soonProblems({ fa: group("m3-other"), en: group("m1-open") }, changes).join(), /fa says m3-other/);
    assert.match(soonProblems({ fa: group(), en: group("m1-open") }, changes).join(), /fa says undefined/);
    // The change ships: its folder moves to the archive and the item stays soon.
    renameSync(join(changes, "m1-open"), join(changes, "archive", "2026-12-23-m1-open"));
    assert.match(soonProblems({ fa: group("m1-open"), en: group("m1-open") }, changes).join(), /m1-open is missing or archived/);
  } finally {
    rmSync(changes, { recursive: true, force: true });
  }
});

test("CLI-37 has no not-offered line and never says tunnel", () => {
  for (const lang of ["fa", "en"] as const) {
    assert.doesNotMatch(JSON.stringify(offers[lang]), /tunnel|تونل|do not offer|ارائه نمی‌دهیم/i);
  }
});

test("CLI-26 the address and the login decide the screen", () => {
  const paths = ["/", "/console", "/bots", "/apps", "/privacy", "/faq", "/showcase", "/@bot"];
  assert.deepEqual(paths.map(path => pageFor(path, false) as string), ["landing", "console", "login", "login", "privacy", "faq", "showcase", "login"]);
  // CLI-81: My bots and My apps are in the dashboard.
  assert.deepEqual(paths.map(path => pageFor(path, true) as string), ["landing", "console", "dashboard", "dashboard", "privacy", "faq", "showcase", "chat"]);
});

test("CLI-56 about and contact open for a visitor and for a logged-in user", () => {
  for (const loggedIn of [false, true]) assert.deepEqual(["/about", "/contact"].map(path => pageFor(path, loggedIn)), ["about", "contact"]);
});

test("CLI-56 the about texts say the same parts in each language and name no owner", () => {
  assert.equal(about.fa.length, about.en.length);
  assert.ok(about.fa.every(part => /[\u0600-\u06FF]/.test(part.title + part.text)));
  assert.ok(about.en.every(part => !/[\u0600-\u06FF]/.test(part.title + part.text)));
  assert.doesNotMatch(JSON.stringify(about), /tunnel|تونل/i);
});

test("CLI-51 each screen has its own address", () => {
  // CLI-81: the old addresses of the screens move into the dashboard (each still has its own address there).
  const paths = ["/chats", "/bots", "/bots/new", "/bots/mofidbot", "/account", "/admin", "/apps"];
  assert.deepEqual(paths.map(path => pageFor(path, true)), paths.map(() => "dashboard"));
  assert.deepEqual(paths.map(path => pageFor(path, false)), paths.map(() => "login"));
  assert.equal(pageFor("/account/security", true), "dashboard");
  assert.equal(botPageUsername("/bots/mofidbot"), "mofidbot");
  assert.equal(botPageUsername("/bots/new"), null);
  assert.equal(botPageUsername("/bots"), null);
  assert.equal(pageFor("/bots/a/b", true), "notFound");
});

test("CLI-40 an unknown address is not found, never the landing page", () => {
  for (const loggedIn of [false, true]) {
    assert.equal(pageFor("/no-such-page", loggedIn), "notFound");
    assert.equal(pageFor("/bots/7", loggedIn), "notFound");
    assert.equal(pageFor("/", loggedIn), "landing");
  }
});

test("CLI-27 privacy page and FAQ say six things with the numbers from the server", () => {
  for (const [lang, n] of [["fa", persian], ["en", english]] as const) {
    const points = privacyPoints(lang, numbers, n);
    const faq = faqItems(lang, numbers, n);
    assert.equal(points.length, 6);
    assert.equal(faq.length, 6);
    for (const text of [points.join(" "), faq.map(item => item.answer).join(" ")]) {
      for (const value of [200, 30, 180]) assert.ok(text.includes(n(value)), `${lang} has ${value}`);
    }
    assert.ok(faq[4]!.answer.includes(n(60)));
  }
  assert.ok(privacyPoints("fa", numbers, persian).join(" ").includes("۱۸۰"));
});

test("CLI-27 the numbers are not in the text: other numbers give other words", () => {
  const other = privacyPoints("en", { ...numbers, access_log_days: 365 }, english).join(" ");
  assert.ok(other.includes("365"));
  assert.ok(!other.includes("180"));
});

test("CLI-28 start categories have names, others are shown as they are", () => {
  assert.equal(categoryName("en", "games"), "Games");
  assert.equal(categoryName("fa", "games"), "بازی");
  assert.equal(categoryName("en", "robots"), "robots");
  assert.equal(initial(" weather"), "W");
  assert.equal(initial("هوا"), "ه");
});

test("CLI-29 the state of each entry has a name", () => {
  const entry = (state: "pending" | "listed" | "refused") => ({ state, description: "", category: "games", icon: false });
  assert.deepEqual(
    [showcaseStateName("en", null), showcaseStateName("en", entry("pending")), showcaseStateName("en", entry("listed")), showcaseStateName("en", entry("refused"))],
    ["Not listed", "Waiting for review", "Listed", "Refused"]);
  assert.equal(showcaseStateName("fa", null), "در نمونه‌کارها نیست");
});

test("CLI-30 the ready prompt names the addresses from the server and no key", () => {
  for (const lang of ["fa", "en"] as const) {
    const text = readyPrompt(lang, numbers.site_url, numbers.bot_api_url);
    for (const address of ["https://dalanet.ir/llms.txt", "https://dalanet.ir/api/mcp", "https://dalanet.ir/dalan.mjs", "https://api.dalanet.ir"]) {
      assert.ok(text.includes(address), `${lang} has ${address}`);
    }
    assert.doesNotMatch(text, /dalan_[A-Za-z0-9]/);
  }
  assert.match(readyPrompt("en", "https://other.ir", "https://bots.other.ir"), /https:\/\/bots\.other\.ir/);
});


test("CLI-126 beginner texts use plain words, not how Dalan works inside", () => {
  const jargon = /long.?poll|getUpdates|relay|tunnel|تونل|public IP|IP عمومی|connects? (only )?out|calls out|outgoing|خروجی|proxy|پروکسی|hash|هش|rate limit|proof of work|Web Push|subdomain|زیردامنه|\bagent\b/i;
  const beginnerKeys = ["siteFlowIntro", "botFlowIntro", "flowInstall", "flowTraffic", "dockerNote", "talkNote", "botsEmptyText", "appsEmptyText",
    "guideLoginNote", "proxyLoginSwitch", "proxyLoginNote", "proxyLoginOn", "proxyLoginOff"] as const;
  for (const lang of ["fa", "en"] as const) {
    const parts: unknown[] = [landing[lang], hero[lang], about[lang], products[lang], offers[lang], security[lang], tryNow[lang], labels[lang],
      faqItems(lang, numbers, lang === "fa" ? persian : english), ...beginnerKeys.map(key => texts[lang][key])];
    for (const part of parts) assert.doesNotMatch(JSON.stringify(part), jargon, JSON.stringify(part).slice(0, 80));
  }
});

test("CLI-126 the hero and the closing call name bots, sites and the console", () => {
  assert.match(hero.en.title, /bot, site and console/);
  assert.match(hero.fa.title, /بات، سایت و کنسول/);
  assert.match(closing.en.glow, /bot, site or console/);
  assert.match(closing.fa.glow, /بات، سایت یا کنسول/);
});

test("CLI-28 the showcase has a page title and a short menu label", () => {
  assert.deepEqual([texts.fa.showcaseTitle, texts.fa.showcase], ["نمونه‌کارهای مشتریان ما", "نمونه‌کارها"]);
  assert.deepEqual([texts.en.showcaseTitle, texts.en.showcase], ["Built by our customers", "Showcase"]);
});
