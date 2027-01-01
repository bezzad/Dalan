import { sampleIcons, sampleServer } from "./svgIcons-fixture";
import { ownerPath, samples } from "./ownerIcons-fixture";
import { test, expect } from "@playwright/test";
import { builtFixture } from "./built-fixture";
import { botName, ChatServer } from "./chat-fixture";
import { appConsent, appFixture, appId, appPath, loginFixture } from "./oauth-fixture";
import { existsSync } from "node:fs";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { projects as fixtureProjects, sessions as fixtureSessions } from "./session-fixture";

// CLI-175: same fixture data, browser revisions, locale and viewport for the before and after runs.
const capture = process.env.DALAN_UI_CAPTURE;
const selected = new Set((process.env.DALAN_UI_CASES ?? "").split(","));
const beforeRoot = process.env.DALAN_UI_SOURCE;
const source = process.env.DALAN_UI_REVISION ?? "working-tree";
type Example = { name: string; path: string; ready: string; cookies?: Record<string, string>; status?: number; gate?: boolean; motion?: boolean; center?: string; settings?: boolean; baselineFile?: string; before?: { path: string; ready: string }; open?: string; fill?: [string, string]; scroll?: string; activeConsole?: boolean; attach?: boolean; sessions?: boolean };

const cases: Example[] = [
  { name: "built", path: "/showcase", ready: ".built article", cookies: { guest: "1" },
    before: { path: "/showcase", ready: ".showcase li" } },
  ...["about", "faq", "privacy"].map(name => ({
    name, path: "/" + name, ready: ".card h2", cookies: { guest: "1" },
  })),
  { name: "contact", path: "/contact", ready: ".support-form", cookies: { guest: "1" } },
  { name: "changelog", path: "/changelog", ready: ".changelog li", cookies: { guest: "1" } },
  { name: "privacy-preferences", path: "/privacy-preferences", ready: ".card.prefs", cookies: { guest: "1" },
    open: ".prefs-item:first-of-type summary", scroll: ".prefs-row.choices" },
  { name: "home", path: "/", ready: ".hero", cookies: { guest: "1" } },
  // CLI-199: the product page: its top, its story in the middle (with motion, so the phone follows the text), and the real case.
  { name: "console-product", path: "/console", ready: ".hero .device.phone", cookies: { guest: "1" }, baselineFile: "client/dist/consolePage.js" },
  { name: "console-product-story", path: "/console", ready: ".story-step", cookies: { guest: "1" }, baselineFile: "client/dist/consolePage.js",
    motion: true, center: ".story-step:nth-child(3) .story-text" },
  { name: "console-product-case", path: "/console", ready: ".case", cookies: { guest: "1" }, baselineFile: "client/dist/consolePage.js", center: ".case" },
  // CLI-26, CLI-201, CLI-202: the console on the home page and in the showcase.
  { name: "console-product-home", path: "/", ready: "#plans .product", cookies: { guest: "1" }, baselineFile: "client/dist/fromDalan.js", center: "#plans .cards" },
  { name: "console-product-home-part", path: "/", ready: ".console-part", cookies: { guest: "1" }, baselineFile: "client/dist/fromDalan.js", center: ".console-part" },
  { name: "console-product-showcase", path: "/showcase", ready: ".from-dalan", cookies: { guest: "1" }, baselineFile: "client/dist/fromDalan.js", center: ".from-dalan .device-pair" },
  { name: "404", path: "/missing-page", ready: ".not-found", status: 404, cookies: { guest: "1" } },
  { name: "guide-index", path: "/guide", ready: ".choices article", cookies: { full: "1" } },
  ...["login-guide", "login-examples"].map(name => ({
    name, path: "/guide/login", ready: "#examples pre", cookies: { guest: "1" },
    before: { path: "/guide/login", ready: ".stepper" },
  })),
  { name: "bot-guide", path: "/guide/bot", ready: "ol.flow", cookies: { full: "1" } },
  { name: "site-guide", path: "/guide/site", ready: "ol.flow", cookies: { full: "1" } },
  // CLI-162: the console guide: its first steps, a step with its pictures, and the help after the steps with an entry open.
  { name: "console-guide", path: "/guide/console", ready: "ol.flow", cookies: { full: "1" }, baselineFile: "client/dist/consoleGuideText.js" },
  { name: "console-guide-pictures", path: "/guide/console", ready: ".flow-beside", cookies: { guest: "1" }, baselineFile: "client/dist/consoleGuideText.js",
    center: ".flow-step:nth-child(8) .flow-beside" },
  { name: "console-guide-help", path: "/guide/console", ready: ".help-item", cookies: { guest: "1" }, baselineFile: "client/dist/consoleGuideText.js",
    open: ".guide-help:nth-of-type(1) .help-item:nth-of-type(2) summary", center: ".help-item[open]" },
  { name: "login", path: "/dashboard/profile", ready: ".login .card", cookies: { guest: "1" } },
  { name: "authorize", path: "/oauth/authorize", ready: ".consent-page h1" },
  { name: "authorize-app", path: "/oauth/authorize", ready: ".consent-page h1" },
  { name: "chat-offline", path: "/@mofidbot", ready: ".offline-bar", cookies: { bot: "offline" } },
  { name: "chat", path: "/@mofidbot", ready: ".messages" },
  { name: "chat-icons", path: "/@mofidbot", ready: ".keys button", cookies: { live: "1" } },
  // CLI-224, CLI-225: a made-up chat: the message menu, the bot's details, both questions and the chat after a clear.
  ...["menu", "delete", "details", "clear", "cleared"].map(name => ({ name: `chat-${name}`, path: "/@mofidbot", ready: ".messages", cookies: { live: "1" } })),
  ...["dashboard-icons", "dashboard-icons-edit", "dashboard-icons-upload"].map(name => ({
    name, path: ownerPath, ready: ".button-icons li", cookies: { full: "1" },
    before: { path: ownerPath, ready: ".bot-head" },
  })),
  { name: "dashboard-apps", path: "/dashboard/apps", ready: ".workspace .card", cookies: { full: "1" } },
  { name: "dashboard-create-login", path: "/dashboard/apps", ready: ".login-app-new", open: ".login-app-new", cookies: { full: "1" },
    before: { path: "/dashboard/apps", ready: ".workspace .card" } },
  { name: "dashboard-login-app", path: appPath, ready: ".app-details", cookies: { full: "1" },
    before: { path: "/dashboard/apps", ready: ".workspace .card" } },
  { name: "dashboard-login", path: "/dashboard/apps/mysite", ready: ".login-site", cookies: { full: "1" } },
  { name: "dashboard-preferences", path: "/dashboard/preferences", ready: ".radio-card" },
  { name: "admin-users", path: "/dashboard/admin/users", ready: "table.admin-table tbody tr", cookies: { persona: "admin" } },
  // CLI-83, CLI-207: the topics, a topic with switches and numbers, and its chips with a wrong number above them.
  { name: "admin-settings", path: "/dashboard/admin/settings", ready: ".topic-list", cookies: { persona: "admin" },
    before: { path: "/dashboard/admin/settings", ready: ".admin .card" } },
  { name: "admin-settings-topic", path: "/dashboard/admin/settings/accounts", ready: ".setting-list", cookies: { persona: "admin" },
    before: { path: "/dashboard/admin/settings", ready: ".admin .card" } },
  { name: "admin-settings-button-icons", path: "/dashboard/admin/settings/bots", ready: ".setting-list", cookies: { persona: "admin" } },
  { name: "admin-settings-chips", path: "/dashboard/admin/settings/accounts", ready: ".chips-field", cookies: { persona: "admin" },
    fill: [".setting-group:nth-of-type(2) .is-number input", "5"], center: ".chips-field",
    before: { path: "/dashboard/admin/settings", ready: ".admin .card" } },
  // CLI-209 to CLI-211: the admin's list of the showcase, and the form of a new site.
  { name: "admin-showcase", path: "/dashboard/admin/showcase", ready: ".showcase-group .rows li", cookies: { persona: "admin" },
    before: { path: "/dashboard/admin/requests", ready: ".admin h2" } },
  { name: "admin-showcase-form", path: "/dashboard/admin/showcase", ready: ".showcase-group .rows li", cookies: { persona: "admin" },
    open: ".list-actions button.new", before: { path: "/dashboard/admin/requests", ready: ".admin h2" } },
  // CLI-214: an entry with a picture for each language.
  { name: "admin-showcase-pictures", path: "/dashboard/admin/showcase", ready: ".showcase-group .rows li", cookies: { persona: "admin" },
    open: ".showcase-games-admin [data-act=edit]", center: ".showcase-form .showcase-picture", before: { path: "/dashboard/admin/requests", ready: ".admin h2" } },
  { name: "support-widget", path: "/guide/bot", ready: ".support-launch", open: ".support-launch",
    cookies: { guest: "1" }, before: { path: "/guide/bot", ready: ".public h2" } },
  { name: "support-admin", path: "/dashboard/admin/messages/8", ready: ".support-thread .messages",
    cookies: { persona: "admin" }, before: { path: "/dashboard/admin/messages", ready: ".admin .card" } },
  { name: "console-chat", path: "/console/", ready: "#home h1" },
  { name: "console-account", path: "/console/", ready: "#home h1", activeConsole: true, open: "#btn-usage" },
  { name: "console-active", path: "/console/", ready: "#home h1", activeConsole: true },
  { name: "console-attach", path: "/console/", ready: "#home h1", activeConsole: true, attach: true },  // CON-304: a photo that waits for the connection
  { name: "console-sessions", path: "/console/#sessions", ready: "#sessions .sess", sessions: true, open: "#btn-archived" },
  { name: "console-network", path: "/console/#settings/network", ready: "#network-list .net-row, #network-list, #network-scan",  // the second: the single connection of main before m329
    before: { path: "/console/#settings", ready: "#set-home" } },
  // CON-361, CON-362: the New connection form with its sample, help, Scan and Choose QR photo
  { name: "console-network-new", path: "/console/#settings/network", ready: "#network-new", open: "#network-new",
    fill: ["#network-link", "hysteria2://x@example.com:443"], scroll: "#network-scan" },
  { name: "console-settings", path: "/console/", ready: "#view-settings", settings: true },
  { name: "gallery-console-files", path: "/console/#gallery", ready: "#gallery-files .file-card",
    baselineFile: "agent/Dalan.Agent/Console/web/files.js", scroll: "#gallery-files" },
  { name: "gallery-console-attach", path: "/console/#gallery", ready: "#gallery-files",
    before: { path: "/console/#gallery", ready: "#gallery-files" }, scroll: "#gallery-attach" },
  { name: "gallery-console", path: "/console/#gallery", ready: "#view-gallery .card",
    baselineFile: "agent/Dalan.Agent/Console/web/gallery.js", open: "#gallery-toggle" },
  ...["passkey-login", "passkey-register", "site-offline", "site-missing"].map(name => ({
    name, path: `/ui-gate/${name}`, ready: "main", gate: true,
    status: name === "site-offline" ? 502 : name === "site-missing" ? 404 : 200,
  })),
  { name: "gallery", path: "/design-system", ready: ".design-system", baselineFile: "client/dist/design-system.js" },
  { name: "gallery-devices", path: "/design-system", ready: ".gallery-devices", baselineFile: "client/dist/story.js", center: ".gallery-devices" },
];

for (const name of selected) {
  if (name && !cases.some(example => example.name === name)) throw new Error(`Unknown visual case: ${name}`);
}

test.describe.configure({ mode: "parallel" });

for (const entry of cases.filter(example => selected.has(example.name))) {
  const variants = [["desktop", "en", "light"], ["mobile", "fa", "dark"]];
  if (entry.name === "chat-icons" || entry.name.startsWith("dashboard-icons") || entry.name.startsWith("console-") || entry.name === "gallery-console" || entry.name.startsWith("support-") ||
      entry.name.startsWith("dashboard-login") || entry.name.startsWith("admin-settings") || entry.name.startsWith("admin-showcase") || entry.name.startsWith("login-") || entry.name === "built" ||
      ["dashboard-create-login", "dashboard-apps", "authorize-app", "gallery"].includes(entry.name)) {
    variants.push(["mobile", "fa", "light"], ["mobile", "en", "dark"], ["mobile", "en", "light"]);
  }
  // Keep the original phone captures. Use the same viewport and locale on both revisions.
  if (!entry.path.startsWith("/console/")) {
    for (const size of ["desktop", "narrow", "landscape"]) {
      for (const lang of ["en", "fa"]) for (const theme of ["light", "dark"]) {
        if (size !== "desktop" || lang !== "en" || theme !== "light") variants.push([size, lang, theme]);
      }
    }
  }
  for (const [size, lang, theme] of variants) {
    test(`${entry.name} ${size} ${lang} ${theme}`, async ({ page, context }, info) => {
      test.skip(!capture, "Set DALAN_UI_CAPTURE to save screenshots");
      const phone = size === "narrow" || size === "landscape";
      test.skip(info.project.name !== `chromium-${phone ? "mobile" : size}`, "Use the matching device");
      if (size === "narrow") await page.setViewportSize({ width: 320, height: 740 });
      if (size === "landscape") await page.setViewportSize({ width: 740, height: 360 });
      test.skip(!!beforeRoot && !!entry.baselineFile && !existsSync(join(beforeRoot, entry.baselineFile ?? "")),
        "New route has no before image");
      test.skip(entry.gate && !process.env.DALAN_UI_GATES, "Build the production gate renderer fixtures");
      await page.clock.setFixedTime(new Date("2026-12-03T17:00:00Z"));
      await page.addInitScript(({ lang, theme }) => {
        localStorage.setItem("dalan.lang", lang);
        localStorage.setItem("dalan.theme", theme);
        localStorage.setItem("dalan.consent", "required");
      }, { lang, theme });
      await context.addCookies(Object.entries(entry.cookies ?? {}).map(([name, value]) => ({ name, value, url: "http://localhost:4173" })));
      await page.emulateMedia({ colorScheme: theme, reducedMotion: entry.motion ? "no-preference" : "reduce" });
      if (entry.name.startsWith("console-network")) await page.route("**/console/api/network", route =>
        route.fulfill({ json: { mode: "v2ray", state: "green", version: "1.14.10", active: "a", max: 10,
          profiles: [{ id: "a", name: "Office", type: "v2ray" }, { id: "b", name: "Home VPS", type: "ssh" }] } }));
      if (entry.activeConsole) await page.route("**/console/api/state", async route => {
        const response = await route.fetch();
        const state = await response.json();
        state.accounts.push({ name: "work", label: "pqpgy work", added: "", note: "" },
          { name: "personal", label: lang === "fa" ? "شخصی" : "Personal", added: "", note: "" });
        state.default_account = "work";
        await route.fulfill({ json: state });
      });
      if (entry.activeConsole) await page.route("**/console/api/usage*", route => route.fulfill({ json: [
        { name: "pc", error: "not signed in" },
        { name: "work", five_hour: { used: 0, resets_at: "2026-12-03T22:00:00Z" },
          seven_day: { used: 100, resets_at: "2026-12-04T17:00:00Z" } },
        { name: "personal", five_hour: { used: 12, resets_at: null } },
      ] }));
      if (entry.sessions) {  // CON-107: the session card fixture, the same data for both revisions
        await page.route("**/console/api/state", async route => {
          const state = await (await route.fetch()).json(); state.projects = fixtureProjects; await route.fulfill({ json: state });
        });
        await page.route("**/console/api/sessions", route => route.fulfill({ json: fixtureSessions(lang as "en" | "fa") }));
      }
      const appScreen = entry.name === "dashboard-create-login" || entry.name === "dashboard-login-app";
      const consentAppName = lang === "fa" ? "کلاس زبان" : "Language class";
      if (entry.name === "authorize-app") await appConsent(page, consentAppName);
      // Only use the fallback view on revisions that predate the fixture.
      const hasFixture = beforeRoot && (
        (entry.name.startsWith("console-network") && existsSync(join(beforeRoot, "agent/Dalan.Agent/Console/web/network.js"))) ||
        (appScreen && existsSync(join(beforeRoot, "client/dist/loginApps.js"))) ||
        (entry.name.startsWith("admin-settings") && existsSync(join(beforeRoot, "client/dist/adminSettings.js"))) ||
        (entry.name.startsWith("admin-showcase") && existsSync(join(beforeRoot, "client/dist/adminShowcase.js"))) ||
        (entry.name.startsWith("support-") && existsSync(join(beforeRoot, "client/dist/support.js"))) ||
        (entry.name.startsWith("login-") && existsSync(join(beforeRoot, "client/dist/loginReference.js")))
      );
      const before = beforeRoot && !hasFixture ? entry.before : undefined;
      if (["dashboard-apps", "dashboard-create-login", "dashboard-login-app"].includes(entry.name)) {
        await page.route("**/api/oauth/apps", route => route.fulfill({ json: { apps: [appFixture()] } }));
        await page.route("**/api/oauth/apps/" + appId, route => route.fulfill({ json: appFixture() }));
      }
      if (entry.name === "dashboard-login")
        await page.route("**/api/oauth/clients", route => route.fulfill({ json: loginFixture() }));
      if (entry.name === "built")
        await page.route("**/built-with-dalan.json", async route => {
          const catalog = await (await route.fetch()).json();
          await route.fulfill({ json: [...catalog, builtFixture] });
        });
      const chat = /^chat-(menu|delete|details|clear|cleared)$/.exec(entry.name)?.[1];
      if (entry.name === "chat-icons") await sampleServer(lang as "en" | "fa").attach(page, false);
      if (chat) await new ChatServer(lang as "en" | "fa").attach(page, false);
      const icons = entry.name.startsWith("dashboard-icons") ? await samples(page) : null;
      const response = await page.goto(entry.gate ? `${entry.path}/${lang}` : before?.path ?? entry.path);
      expect(response?.status()).toBe(entry.status ?? 200);
      if (entry.settings) await page.locator('.tabs [data-view="settings"], #btn-settings').first().click();  // the before run has the old header gear
      await expect(page.locator(before?.ready ?? entry.ready).first()).toBeVisible();
      if (entry.name === "chat-icons" && !beforeRoot) await expect(page.locator(".button-icon")).toHaveCount(sampleIcons);
      if (entry.name === "built") {
        await page.locator(".showcase-sites img").evaluateAll(images =>
          Promise.all(images.map(image => (image as HTMLImageElement).decode())));
      }
      if (entry.name === "authorize-app" && !beforeRoot) {
        await expect(page.locator(".consent .app-identity")).toContainText(consentAppName);
        await expect(page.locator(".app-identity img")).toBeVisible();
      }
      if (entry.activeConsole) {
        await page.locator(entry.ready).first().click();
        await page.locator("#input").fill(lang === "fa" ? "چیدمان موبایل را بررسی کن." : "Review the mobile layout.");
        await page.locator("#composer").evaluate(form => (form as HTMLFormElement).requestSubmit());
        await expect(page.locator("#chat-project .proj-name, #chat-project .chat-role, #chat-project .badge, #chat-title .badge, #chat-title .title-text").first()).toBeVisible();
        await page.evaluate(() => {
          const console = window as any;
          console.onEvent({ t: "state", busy: true, sid: "fixture" });
          console.onEvent({ t: "tool", name: "Read", summary: "docs/CONSOLE-UI.md", id: "read", input: {} });
          console.onEvent({ t: "result", id: "read", text: "OK" });
          console.onEvent({ t: "tool", name: "Bash", summary: "npm test", id: "bash", input: { command: "npm test" } });
        });
      }
      if (entry.activeConsole) await page.waitForFunction("S.usage.some(a => a.name === 'work')");
      if (entry.attach) {
        await page.route("**/console/api/upload**", route => {
          const q = new URL(route.request().url()).searchParams;
          return q.get("offset") === "0" ? route.fulfill({ json: { offset: Math.round(Number(q.get("total")) * 0.4) } }) : route.abort("failed");
        });
        await page.locator("#file").setInputFiles(join(process.cwd(), "../../client/public/console-shots/chat-fa-light.webp"));
        await expect(page.locator("#attach .tile .pct")).toContainText(lang === "fa" ? "۴۰" : "40");
        if (!beforeRoot) await expect(page.locator("#attach .attach-state")).toBeVisible();
      }
      // The before run stops where the old page has no such button.
      if (chat) {
        await expect(page.locator(".messages li")).toHaveCount(6);
        if (chat === "menu" || chat === "delete") {
          await page.locator('.messages li[data-id="5"] p').click({ button: "right", position: { x: 24, y: 8 } });
          await expect(page.locator(".message-menu")).toBeVisible();
          if (chat === "delete" && !beforeRoot) await page.locator(".message-menu button.danger").click();
        } else {
          await page.locator("header.bot button.bot-info").click();
          await expect(page.locator("dialog.bot-info")).toContainText(botName[lang as "en" | "fa"]);
          if (!beforeRoot) await page.locator("dialog.bot-info button.danger").scrollIntoViewIfNeeded();
          if (chat !== "details" && !beforeRoot) await page.locator("dialog.bot-info button.danger").click();
          if (chat === "cleared" && !beforeRoot) {
            await page.locator("dialog.ask button.danger").click();
            await expect(page.locator(".messages li")).toHaveCount(0);
          }
        }
      }
      if (icons && !before) {
        const card = page.locator(".button-icons");
        if (entry.name === "dashboard-icons-edit") {
          await card.locator("li:first-child .acts button:nth-child(2)").click();
          await expect(card.locator("form .icon-mask")).toHaveCount(2);
        }
        if (entry.name === "dashboard-icons-upload") {
          await card.locator(".new").click();
          await card.locator("input[type=file]").setInputFiles({ name: "Summer.png", mimeType: "image/png", buffer: icons });
          await card.locator(".radio-card").last().click();
          await expect(card.locator("form canvas")).toHaveCount(2);
        }
      }
      if (!before && entry.open) await page.locator(entry.open).click();
      if (!before && entry.fill) await page.locator(entry.fill[0]).fill(entry.fill[1]);
      if (!before && entry.scroll) await page.locator(entry.scroll).scrollIntoViewIfNeeded();
      if (!entry.gate) await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
      // The old standalone gates defaulted to Persian when presenting bilingual content.
      if (!entry.gate || !beforeRoot || existsSync(join(beforeRoot, "ui/tokens.css")) || entry.name === "site-missing") {
        await expect(page.locator("html")).toHaveAttribute("dir", lang === "en" ? "ltr" : "rtl");
      }
      await page.evaluate(async () => { await document.fonts.ready; });
      if (entry.name === "admin-settings-button-icons") {
        const name = lang === "fa" ? "آیکن‌های دکمه" : "Button icons";
        const group = page.locator(".setting-group").filter({ has: page.getByRole("heading", { name, exact: true }) });
        if (!beforeRoot) await expect(group.locator(".admin-setting")).toHaveCount(9);
        // Before the new group, Buttons occupied the same position.
        const target = await group.count() ? group : page.locator(".setting-group").nth(2);
        await target.evaluate(node => node.scrollIntoView({ block: "start", behavior: "instant" }));
      }
      if (!before && entry.name === "dashboard-create-login") {
        await page.locator(".login-app-form").evaluate(node => node.scrollIntoView({ block: "start", behavior: "instant" }));
      }
      if (!before && entry.center) {
        await page.locator(entry.center).first().evaluate(node => node.scrollIntoView({ block: "center", behavior: "instant" }));
        await page.waitForTimeout(500);  // the observer and the cross-fade
      }
      if (entry.name.startsWith("console-product") || entry.name === "console-guide-pictures" || entry.name === "gallery-devices") {
        await page.waitForFunction(() => [...document.querySelectorAll<HTMLImageElement>(".device img")].filter(image => {
          const box = image.getBoundingClientRect();
          return box.width > 0 && box.bottom > 0 && box.top < innerHeight;
        }).every(image => image.complete && image.naturalWidth > 0));
        // A loaded picture is drawn only after its decode.
        await page.locator(".device img").evaluateAll(images => Promise.all(
          (images as HTMLImageElement[]).filter(image => image.complete && image.naturalWidth > 0).map(image => image.decode())));
      }
      if (entry.name === "dashboard-login") {
        const focus = page.locator(beforeRoot ? ".login-site" : ".oauth-rules");
        await focus.evaluate(node => node.scrollIntoView({ block: "start", behavior: "instant" }));
      }
      if (entry.name === "login-guide" || entry.name === "login-examples") {
        const focus = page.locator(before ? ".stepper" : entry.name === "login-guide" ? "#reference" : "#examples");
        await focus.evaluate(node => node.scrollIntoView({ block: "start", behavior: "instant" }));
      }
      if (icons) {
        await page.locator(before ? ".bot-head" : ".button-icons").evaluate(el => el.scrollIntoView({ block: "start", behavior: "instant" }));
      }
      const layout = await page.evaluate(() => ({
        url: location.pathname, direction: document.documentElement.dir, width: innerWidth, height: innerHeight,
        scrollWidth: document.documentElement.scrollWidth,
      }));
      const directory = join(capture!, `chromium-${size}`);
      await mkdir(directory, { recursive: true });
      const key = `${entry.name}-${lang}-${theme}`;
      const path = join(directory, `${key}.png`);
      await page.screenshot({ path, animations: "disabled", caret: "hide" });
      await writeFile(join(directory, `${key}.json`), JSON.stringify({ fixture: true, source, theme, lang, ...layout }));
    });
  }
}
