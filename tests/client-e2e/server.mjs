// The test server of the browser tests (CLI-87, CLI-89, CLI-90, SEC-16, CLI-157, CLI-161, CON-30, CON-31). Two origins, like Dalan in production:
// - the app (http://localhost:APP_PORT): client/dist (and index.html for a few app pages) and harness.html, which sets a cookie and localStorage like a logged-in page;
// - the view host (http://127.0.0.1:VIEW_PORT): only GET /v/report, the sample report with the SEC-16 headers.
// Plain Node, no packages.
import { adminSettings, savedSetting } from "./settings-fixture.mjs";
import { createServer } from "node:http";
import { readFileSync, existsSync, statSync } from "node:fs";
import { extname, join, normalize } from "node:path";
import { fileURLToPath } from "node:url";
import { gateAnswer } from "./passkey-gate.mjs";
import { report } from "./report.mjs";
import { showcaseEntries, showcaseListed, showcasePicture } from "./showcase-fixture.mjs";

const here = fileURLToPath(new URL(".", import.meta.url));
const uiRoot = process.env.DALAN_UI_SOURCE ?? join(here, "../..");
const dist = join(uiRoot, "client/dist");
const appPort = Number(process.env.APP_PORT ?? 4173);
const viewPort = Number(process.env.VIEW_PORT ?? 4174);
const appOrigin = `http://localhost:${appPort}`;
// SEC-04: the page's real CSP, read from the host's own source.
const pageCsp = /const string policy = "([^"]+)"/.exec(readFileSync(join(uiRoot, "src/Dalan.Host/SecurityHeaders.cs"), "utf8"))[1];
const types = { ".html": "text/html; charset=utf-8", ".js": "text/javascript", ".css": "text/css", ".png": "image/png", ".webp": "image/webp", ".svg": "image/svg+xml", ".woff2": "font/woff2", ".webmanifest": "application/manifest+json" };

// CLI-101, CLI-102: the answers of the app's /api calls for its own pages: a logged-in builder with no key and no site.
// Served here, not by page.route: WebKit sends some of these calls past the route.
const user = { id: 1, name: "Test", username: "test", email: "test@example.com", has_password: true, has_phone: true, admin: false, builder: "approved", has_github: false };
const answers = {
  "/api/public/showcase": { entries: showcaseEntries },
  "/api/me": user,
  "/api/public/settings": { history_messages: 100, history_days: 30, access_log_days: 180, file_days: 30, update_expiry_seconds: 60, site_url: appOrigin, bot_api_url: appOrigin, contact_max_length: 2000, version: "v1.2.3" },
  "/api/account/keys": { keys: [] },
  "/api/sites": { domain: "localhost", scheme: "http", tunnel_url: "", sites: [] },
  "/api/builder/bots": { bots: [] },
  // The app's own numbers: their defaults are enough here.
  "/api/settings": { max_text_length: 4096, max_caption_length: 1024, max_file_size_mb: 20, speech_file_mb: 20, speech_file_seconds: 600, speech_enabled: true, speech_pack_mb: 40, speech_load_seconds: 90, speech_wait_seconds: 10, speech_idle_seconds: 600 },
  "/api/auth/settings": {},
  "/api/admin/contact": { rows: [
    { id: 8, user_id: 11, email: "guest@example.com", text: "The site does not open after setup.",
      address: "203.0.113.8", port: 42000, at: "2026-12-03T16:00:00Z", read: false },
  ] },
  "/api/admin/support": { rows: [
    { id: 8, subject: "Install mysite", email: "guest@example.com", user_id: 11,
      preview: "The site does not open after setup.", updated_at: "2026-12-03T16:00:00Z", unread: true, resolved: false },
  ] },
  "/api/admin/support/8": { id: 8, subject: "Install mysite", read: true, resolved: false, before: null,
    sender: { user_id: 11, email: "guest@example.com", guest_verified_at: null },
    messages: [
      { id: null, text: "The site does not open after setup.", at: "2026-12-03T16:00:00Z", from_support: false },
      { id: 15, text: "We updated the settings. Please try again.", at: "2026-12-03T16:15:00Z", from_support: true },
    ],
  },
  "/api/inbox": { notices: [], unread: 0 },
  // CLI-115, CLI-116: the chat of @mofidbot, with a reply keyboard, so the header, the box and its buttons are drawn.
  "/api/bots/by-username/mofidbot": { id: 4, username: "mofidbot", name: "Mofid", icon_version: 0, started: true, suspended: false },
  // CLI-153: a bot of the builder that is linked to the PC with the console: the server gives console_url.
  "/api/bots/by-username/pcbot": { id: 5, username: "pcbot", name: "PC bot", icon_version: 0, started: true, suspended: false, console_url: `${appOrigin}/console/` },
  "/api/bots/5/messages": { pinned: null, messages: [{ id: 1, version: 1, from: "user", text: "/start", date: "2026-11-28T20:00:00Z" }] },
  "/api/bots/5/status": { online: true, slow: false, last_seen: null },
  "/api/bots/5/commands": { commands: [] },
  "/api/bots/4/messages": { pinned: null, messages: [
    { id: 1, version: 1, from: "user", text: "/start", date: "2026-11-28T20:00:00Z" },
    { id: 2, version: 2, from: "bot", text: "Tehran · 7°C, Mostly clear\nTomorrow 5° / 17°", date: "2026-11-28T20:00:01Z",
      reply_keyboard: [["🦊", "🔷", "♻️", "✉️"], ["⚙️", "💻"]] },
  ] },
  "/api/bots/4/status": { online: true, slow: false, last_seen: null },
  "/api/bots/4/button-icons": { version: 0, icons: [] },
  "/api/bots/5/button-icons": { version: 0, icons: [] },
  "/api/bots/4/commands": { commands: [{ command: "start", description: "Start" }] },
};

// CLI-110: with the cookie `full=1` the builder has one bot, one site and one key, so the lists are not empty.
const full = {
  "/api/builder/bots": { bots: [{ id: 4, username: "mofidbot", name: "Mofid", created_at: "2026-11-01T00:00:00Z", online: true, slow: false, last_seen: null, suspended: false, icon_version: 0, showcase: null }] },
  "/api/sites": { domain: "localhost", scheme: "http", tunnel_url: "", sites: [{ id: 1, name: "mysite", url: "http://mysite.localhost", online: true }] },
  "/api/account/keys": { keys: [{ id: 1, name: "laptop", created_at: "2026-11-01T00:00:00Z", expires_at: "2027-11-01T00:00:00Z", addresses: [] }] },
  "/api/showcase": { categories: ["tools"], bots: [] },
  "/api/oauth/clients": { clients: [], methods: { sms: true, email: true }, fresh_proof_seconds: 600,
    scopes: ["openid", "profile", "email", "phone", "offline_access"] },
  // SITE-27: 25 requests, oldest first, the newest `/hello`, so the guide shows 10 and the app's page pages of 20 (CLI-156, SITE-45).
  "/api/sites/1/requests": { requests: [...Array.from({ length: 24 }, (_, index) => ({ id: index + 1, at: "2026-11-28T15:00:00Z", address: "1.2.3.4", method: "GET", path: `/page${index + 1}`, status: 200, ms: 5 })),
    { id: 25, at: "2026-11-28T16:00:00Z", address: "5.6.7.8", method: "GET", path: "/hello", status: 200, ms: 12 }] },
};
// CLI-153: with the cookie `console=1` the builder owns @mofidbot (not linked to a site) and has a console site (login mode passkey).
const consoleOwner = {
  "/api/builder/bots": full["/api/builder/bots"],
  "/api/sites": { domain: "localhost", scheme: "http", tunnel_url: "", sites: [{ id: 2, name: "console", url: `${appOrigin}/console/`, online: true, login_mode: "passkey" }] },
};
answers["/api/showcase"] = full["/api/showcase"];
answers["/api/oauth/apps"] = { apps: [] };
answers["/api/oauth/clients"] = full["/api/oauth/clients"];

// CLI-164: `console` is taken by another builder; with the cookie `console=on` or `console=off` the builder already has the
// console site "terminal" (login mode passkey), online or not.
answers["/api/sites/free"] = { free: ["shell", "terminal"] };
const consoleSite = online => ({ domain: "localhost", scheme: "http", tunnel_url: "",
  sites: [{ id: 3, name: "terminal", url: "http://terminal.localhost", online, login_mode: "passkey" }] });

// CLI-112: with the cookie `guest=1` nobody is logged in, so an app page shows the login screen with every way on.
const guest = {
  "/api/auth/settings": { dev_login: true, email_login: true, github_login: true, password_min_length: 8, name_max_length: 64 },
};

// CLI-157, CLI-161: the own domains of "mysite". The cookie `dom` picks what the server has: none, waiting, active or failed;
// `check` picks what Check answers: nothing found, only the TXT, or all three parts.
const token = "dalan-k7q2m4xw9ztn3bva5hrc6ed8yfgs2jpu";
const records = [
  { type: "CNAME", name: "www", full_name: "www.example.ir", value: "mysite.dalans.ir" },
  { type: "TXT", name: "_dalan.www", full_name: "_dalan.www.example.ir", value: token },
];
const domainOf = state => ({
  id: 7, host: "www.example.ir", site: "mysite", owner_user_id: 1, state, error: state === "active" ? null : "txt_missing",
  url: "https://www.example.ir", created_at: "2026-12-02T10:00:00Z", verified_at: state === "active" ? "2026-12-02T10:05:00Z" : null,
  last_checked_at: "2026-12-02T10:05:00Z", records,
});
const checks = {
  none: { txt: false, points: false, certificate: false, txt_error: "txt_missing", points_error: "points_missing" },
  txt: { txt: true, points: false, certificate: false, txt_error: null, points_error: "points_elsewhere" },
  done: { txt: true, points: true, certificate: true, txt_error: null, points_error: null },
};
function domainAnswer(request, path) {
  const cookie = request.headers.cookie ?? "";
  const state = /(?:^|; )dom=(\w+)/.exec(cookie)?.[1] ?? "none";
  const check = /(?:^|; )check=(\w+)/.exec(cookie)?.[1] ?? "none";
  if (path === "/api/sites/1/domains" && request.method === "GET")
    return { enabled: true, limit: 3, target: "mysite.dalans.ir", domains: state === "none" ? [] : [domainOf(state)] };
  if (path === "/api/sites/1/domains" && request.method === "POST") return domainOf("waiting");
  if (path === "/api/sites/1/domains/7/check") {
    const answer = checks[check] ?? checks.none;
    return { domain: domainOf(answer.txt && answer.points ? "active" : "waiting"), ...answer };
  }
  if (path === "/api/admin/domains") return { domains: state === "none" ? [] : [domainOf(state)] };
  return undefined;
}

// CON-30, CON-31: the console's own page (agent/Dalan.Agent/Console/web) under /console/, with the answers of its /api calls
// for one project (ArcaneBot) and no session; its event stream opens and stays quiet. Like the agent, {{V}} is a build id.
const consoleWeb = join(uiRoot, "agent/Dalan.Agent/Console/web");
const consoleAnswers = {
  "/console/api/state": { user: "test", csrf: "x", accounts: [{ name: "pc", label: "pc", added: "", note: "" }], workspaces: [], projects: [{ name: "ArcaneBot", folders: ["/work/arcane"] }],
    shell_enabled: false, default_account: "pc", chats_dir: "/home/test/.local/share/dalan/console-chats", version: { status: "ok", installed: "2.1.0", message: "" }, chats: [], terms: [],
    models: { claude: ["default", "opus", "sonnet"], codex: ["gpt-5"], strong: { claude: "opus", codex: "default" }, efforts: { claude: ["low", "medium", "high", "xhigh", "max"], codex: ["low", "medium", "high", "xhigh"] }, free: ["*instant*"], codex_installed: false },
    main_defaults: { engine: "claude", mode: "auto", "model.claude": "default", "model.codex": "default", "model.cloud": "default", "effort.claude": "default", "effort.codex": "default" }, main_saved: false },  // CON-142
  "/console/api/network": { mode: "off", state: "off", version: "", active: "", profiles: [], max: 10 },
  "/console/api/usage": [], "/console/api/codex-usage": [], "/console/api/sessions": [
    ...["one", "two", "three"].map((name, index) => ({ id: `aaaaaaa${index}-bbbb-cccc-dddd-eeeeeeeeeeee`, cwd: "/work/arcane", title: `Session ${name}`, named: true, first: "", last: "", created: 1, last_activity: 1764700000 - index, allowed: true, archived: false, project: "ArcaneBot" })),
    { id: "ffffffff-bbbb-cccc-dddd-eeeeeeeeeeee", cwd: "/elsewhere", title: "Outside", named: true, first: "", last: "", created: 1, last_activity: 1764600000, allowed: false, archived: false, project: null },
  ], "/console/api/build": { build: "test" },
  // CON-168: the project's usage on its settings' Usage tab, and the memory its Memory tab lists
  "/console/api/projects/usage": { project: "ArcaneBot", days: 90, total: 184250, sessions: 2, threads: 1, rows: [
    { sid: "aaaaaaa0-bbbb-cccc-dddd-eeeeeeeeeeee", title: "Session one", thread: false, tokens: 120400 },
    { sid: "aaaaaaa1-bbbb-cccc-dddd-eeeeeeeeeeee", title: "Review the release notes", thread: true, tokens: 51850 },
    { sid: "aaaaaaa2-bbbb-cccc-dddd-eeeeeeeeeeee", title: "Session three", thread: false, tokens: 12000 },
  ] },
  "/console/api/memory": { max: 8000, used: 96, items: [
    { id: "a1", text: "Never push straight to main.", project: "", added: "2026-12-01" },
    { id: "a2", text: "Run the tests before each pull request.", project: "ArcaneBot", added: "2026-12-09" },
  ] },
};
const chatStreams = new Set(), termStreams = new Set();
function consoleAnswer(request, response, path) {
  if (!path.startsWith("/console/")) return false;
  if (path === "/console/sse/chat" || path === "/console/sse/term") {
    response.writeHead(200, { "Content-Type": "text/event-stream", "Cache-Control": "no-cache" });
    response.write(`data: ${JSON.stringify({ t: "stream", id: "s1" })}\n\n`);
    const streams = path === "/console/sse/chat" ? chatStreams : termStreams;
    streams.add(response); response.on("close", () => streams.delete(response));
    return true;
  }
  if (path === "/console/api/stream") {  // CON-113: like the console, every message the page sends is answered with an ack
    let text = "";
    request.on("data", part => { text += part; });
    request.on("end", () => {
      for (const m of JSON.parse(text || "{}").msgs ?? [])
        if (m.t === "send" && m.id) for (const s of chatStreams) s.write(`data: ${JSON.stringify({ t: "ack", id: m.id, ok: true })}\n\n`);
        else if (m.t === "unqueue") for (const s of chatStreams) s.write(`data: ${JSON.stringify({ t: "unqueued", qid: m.id, removed: true })}\n\n`);  // CON-277
      response.writeHead(200, { "Content-Type": "application/json" }).end('{"ok":true}');
    });
    return true;
  }
  const answer = consoleAnswers[path];
  if (answer) { response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify(answer)); return true; }
  if (path === "/console/api/sessions/bulk") {  // CON-37: answers as if all went well
    let text = "";
    request.on("data", part => { text += part; });
    request.on("end", () => response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify({ done: JSON.parse(text).sids.length, failed: [] })));
    return true;
  }
  if (path.startsWith("/console/api/")) { response.writeHead(200, { "Content-Type": "application/json" }).end("{}"); return true; }
  const name = path === "/console/" ? "index.html" : path.replace("/console/static/", "");
  const shared = ["tokens.css", "controls.css"].includes(name);
  // The console's own copy; an older tree (the screenshots of main) took the site's.
  const styles = [join(consoleWeb, "../ui"), join(uiRoot, "ui")].find(folder => existsSync(folder));
  const file = normalize(join(shared ? styles : consoleWeb, name));
  if ((!shared && !file.startsWith(consoleWeb)) || !existsSync(file) || statSync(file).isDirectory()) { response.writeHead(404).end(); return true; }
  let body = readFileSync(file);
  if (name === "index.html") {
    body = body.toString("utf8").replaceAll("{{NAME}}", "Dalan Console").replaceAll("{{V}}", "test")
      .replaceAll("{{BUILD}}", "fixture").replaceAll("{{VERSION}}", "2.1.0")
      .replaceAll("{{TOUCH_ICON}}", "static/apple-touch-icon.png").replaceAll("{{MANIFEST}}", "static/manifest.webmanifest");
  } else if (extname(file) === ".js") body = body.toString("utf8").replaceAll("{{V}}", "test");
  response.writeHead(200, { "Content-Type": types[extname(file)] ?? "application/octet-stream" }).end(body);
  return true;
}

// SITE-55, SITE-56, SITE-75: Dalan's passkey pages with their real scripts, style and words (src/Sites/Dalan.Sites/Passkeys) and stand-in
// calls; only the markup is copied from PasskeyPage.cs. The cookie `mark=1` is the device mark (SITE-54). The options name the credential
// "cred1" (base64url Y3JlZDE), which the spec may put in Chromium's virtual authenticator; the calls that finish answer where the page goes next.
const passkeyFile = name => readFileSync(join(uiRoot, "src/Sites/Dalan.Sites/Passkeys", name), "utf8");
const sharedStyle = name => readFileSync(join(uiRoot, "ui", name), "utf8");
/** The language as PageLanguage.cs picks it; the stand-in cookie is `lang`, since this server has no https. */
function passkeyLanguage(request, query) {
  const known = value => value === "fa" || value === "en" ? value : null;
  return known(query.get("lang")) ?? known(/(?:^|; )lang=(\w*)/.exec(request.headers.cookie ?? "")?.[1])
    ?? ((request.headers["accept-language"] ?? "").startsWith("en") ? "en" : "fa");
}
function passkeyPage(request, response, kind, main) {
  const query = new URL(request.url, appOrigin).searchParams, lang = passkeyLanguage(request, query);
  const texts = JSON.parse(passkeyFile("texts.json"))[lang], page = texts.page, own = kind === "device" || kind === "bot" ? kind : "passkey";
  const t = (key, tag = "span", attributes = "") => `<${tag} data-t="${key}"${attributes}>${page[key].replace("{minutes}", "5")}</${tag}>`;
  response.writeHead(200, { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store",
    ...(query.get("lang") === lang ? { "Set-Cookie": `lang=${lang}; Path=/` } : {}),
    "Content-Security-Policy": "default-src 'none'; script-src 'nonce-n1'; style-src 'nonce-n1'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'" })
    .end(`<!doctype html><html lang="${lang}" dir="${lang === "en" ? "ltr" : "rtl"}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>${page.brand} · mysite</title><style nonce="n1">${sharedStyle("tokens.css")}${sharedStyle("controls.css")}${passkeyFile("page.css")}</style></head><body>
<button id="language" type="button" class="round" data-label="language" title="${page.language}" aria-label="${page.language}"><svg viewBox="0 0 24 24"><path d="M3 12h18"/></svg></button>
${main(t, page)}
<script id="texts" type="application/json">${JSON.stringify({ ...texts.script, ...texts[own] })}</script>
<script nonce="n1">${passkeyFile("language.js")}
${passkeyFile({ passkey: "passkey.js", device: "device.js", bot: "bot.js" }[own])}</script></body></html>`);
  return true;
}
gateAnswer.next = passkeyAnswer;  // the page itself, after a slow line
let deviceCodes = 0;
const challenge = Buffer.from("challenge-challenge-challenge-32").toString("base64url");
function passkeyAnswer(request, response, path) {
  if (!path.startsWith("/.dalan/passkey")) return false;
  const json = body => response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify(body));
  if (request.method === "POST") {
    if (path === "/.dalan/passkey/login/options") json({ challenge, rpId: "localhost", allowCredentials: [], userVerification: "required", timeout: 5000 });
    else if (path === "/.dalan/passkey/register/options") json({ challenge, rp: { id: "localhost", name: "Dalan" },
      user: { id: Buffer.from("owner-handle").toString("base64url"), name: "Builder", displayName: "Builder" },
      pubKeyCredParams: [{ type: "public-key", alg: -7 }], timeout: 5000, attestation: "none",
      authenticatorSelection: { residentKey: "required", userVerification: "required" },
      excludeCredentials: [{ type: "public-key", id: "Y3JlZDE" }] });
    else if (path === "/.dalan/passkey/login") json({ next: "/passkey-done?by=login" });
    else if (path === "/.dalan/passkey/register") json({ next: "/passkey-done?by=register" });
    else if (path === "/.dalan/passkey/device") {
      deviceCodes++;
      const link = lang => ({ url: `http://localhost:4173/.dalan/passkey/register?lang=${lang}#token${deviceCodes}`,
        svg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 29 29" data-code="${deviceCodes}" data-lang="${lang}"><rect width="29" height="29" fill="#ffffff"/><path fill="#000000" d="M4 4h7v7H4zM18 4h7v7h-7zM4 18h7v7H4z"/></svg>` });
      json({ ...link("fa"), links: { fa: link("fa"), en: link("en") }, expires_at: new Date(Date.now() + 5 * 60_000).toISOString() });
    }
    else if (path === "/.dalan/passkey/approve") {
      let text = "";
      request.on("data", part => { text += part; });
      request.on("end", () => {
        const { code } = JSON.parse(text || "{}");
        if (code === "123456") json({ site: "console" });
        else response.writeHead(400, { "Content-Type": "application/json" }).end(JSON.stringify({ error: "code_not_found" }));
      });
    }
    else response.writeHead(404).end();
    return true;
  }
  // SITE-61, SITE-62: the device page.
  if (path === "/.dalan/passkey/device") return passkeyPage(request, response, "device", (t, page) => `<main data-kind="device" data-back="/">${t("device.title", "h1")}
${t("device.note", "p")}<div id="qr" role="img" data-label="device.qr" aria-label="${page["device.qr"]}"></div><p id="left"></p>
<div class="row"><button id="copy" type="button" class="second">${t("device.copy")}</button><button id="new" type="button" class="primary">${t("device.new")}</button></div>
<section>${t("device.approve.title", "h2")}${t("device.approve.note", "p")}<input id="code" maxlength="6" data-label="device.code" aria-label="${page["device.code"]}">
<button id="approve" type="button" class="second">${t("device.approve")}</button></section>
<a id="back" class="button second" href="/">${t("device.back")}</a><small><bdi dir="ltr">mysite</bdi> · ${t("brand")}</small></main><div id="toast" role="status" hidden></div>`);
  if (path === "/.dalan/passkey/bot") return passkeyPage(request, response, "bot", t => `<main data-kind="bot">${t("bot.title", "h1")}${t("bot.note", "p")}
<p id="error" role="alert"></p><small><bdi dir="ltr">mysite</bdi> · ${t("brand")}</small></main>`);
  const kind = path === "/.dalan/passkey/register" ? "register" : path === "/.dalan/passkey" ? "login" : "";
  if (!kind) { response.writeHead(200, { "Content-Type": "text/html; charset=utf-8" }).end("<p>Dalan login</p>"); return true; }
  const mark = /(?:^|; )mark=1/.test(request.headers.cookie ?? "") ? "1" : "0";
  // SITE-60: the cookie `add=0` is an owner who has a passkey: no Dalan login, the new-device line instead.
  const open = /(?:^|; )add=0/.test(request.headers.cookie ?? "") ? "0" : "1";
  return passkeyPage(request, response, kind, t => `<main data-kind="${kind}" data-mark="${mark}" data-login="1" data-add="${open}">
${t(`${kind}.title`, "h1")}${t(`${kind}.note`, "p")}
${kind === "register" ? `<label>${t("register.name")}<input id="name" maxlength="60" dir="auto" autocomplete="off"></label>` : ""}
<button id="go" type="button" class="primary">${t(`${kind}.go`)}</button><p id="error" role="alert"></p>
${kind === "register" ? t("register.hint", "p", ' id="hint" class="quiet" hidden') : open === "1"
    ? `<a id="add" class="button second" href="/.dalan/passkey/add" hidden>${t("login.add")}</a>` : t("login.newdevice", "p", ' id="newdevice" class="quiet" hidden')}
<small><bdi dir="ltr">mysite</bdi> · ${t("brand")}</small></main>`);
}

const adminUser = { ...user, created_at: "2026-11-01T00:00:00Z", suspended: false, bots: 1 };
const adminBot = { ...full["/api/builder/bots"].bots[0], owner_user_id: user.id, users: 18 };
const counts = { views: 32, visitors: 12, users: 4, bots: 1, sites: 1, demos: 0 };
const visualAnswers = {
  "/api/chats": { chats: [] },
  "/api/account/sessions": { sessions: [] },
  "/api/admin/overview": { users: 4, users_new_7d: 2, bots: 1, bots_online: 1, builder_requests: 0, showcase_requests: 0, unread_messages: 0, sites_online: 1 },
  "/api/admin/users": { users: [adminUser] },
  "/api/admin/users/1": { user: adminUser, bots: [adminBot] },
  "/api/admin/bots": { bots: [adminBot] },
  "/api/admin/bots/4": { bot: adminBot, owner: adminUser },
  "/api/admin/agent-updates": { versions: [] },
  "/api/admin/stats": { time_zone: "UTC", today: "2026-12-03", days: [{ day: "2026-12-03", ...counts }], totals: { day: null, ...counts }, top_pages: [{ path: "/", views: 24 }] },
  "/api/admin/funnel": { steps: [{ step: "joined", users: 4 }, { step: "phone", users: 2 }], stuck: null },
  "/api/admin/settings": adminSettings(),
  "/api/admin/showcase": { entries: [] },
  "/api/admin/showcase/listed": showcaseListed,
  "/api/admin/contact": { rows: [] },
  "/api/admin/audit": { rows: [] },
  "/api/admin/access-log": { rows: [] },
  "/api/admin/backups": { backups: [], deleting: [], retention: null },
};

createServer((request, response) => {
  const path = new URL(request.url, appOrigin).pathname;
  if (gateAnswer(request, response, path, consoleAnswers["/console/api/state"])) return;
  if (consoleAnswer(request, response, path)) return;
  if (passkeyAnswer(request, response, path)) return;
  const gate = /^\/ui-gate\/(passkey-login|passkey-register|site-offline|site-missing)\/(en|fa)$/.exec(path);
  if (gate && process.env.DALAN_UI_GATES) {
    const [, name, lang] = gate;
    const csp = name.startsWith("passkey-")
      ? { "Content-Security-Policy": "default-src 'none'; script-src 'nonce-ui-fixture'; style-src 'nonce-ui-fixture'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'" }
      : {};
    const status = name === "site-offline" ? 502 : name === "site-missing" ? 404 : 200;
    response.writeHead(status, { "Content-Type": types[".html"], ...csp })
      .end(readFileSync(join(process.env.DALAN_UI_GATES, `${name}-${lang}.html`)));
    return;
  }
  // CLI-198: with the cookie `live=1` the app's live stream opens and stays quiet, so the page shows "connected".
  if (path === "/api/events" && /(^|; )live=1/.test(request.headers.cookie ?? "")) {
    response.writeHead(200, { "Content-Type": "text/event-stream", "Cache-Control": "no-cache" });
    response.write(": open\n\n");
    return;
  }
  if (path === "/passkey-done") { response.writeHead(200, { "Content-Type": "text/html; charset=utf-8" }).end("<p>done</p>"); return; }
  const domain = domainAnswer(request, path);
  if (domain) {
    response.writeHead(request.method === "POST" && path.endsWith("/domains") ? 201 : 200, { "Content-Type": "application/json" }).end(JSON.stringify(domain));
    return;
  }
  // ADM-41, REL-73: the pictures of the public showcase.
  const showcase = showcasePicture(path, new URL(request.url, appOrigin).searchParams.get("lang"));
  if (showcase) {
    response.writeHead(200, { "Content-Type": showcase.type }).end(showcase.bytes);
    return;
  }
  if (path.startsWith("/api/") && /(^|; )guest=1/.test(request.headers.cookie ?? "")) {
    const body = guest[path] ?? (path === "/api/me" ? undefined : answers[path]);
    response.writeHead(body ? 200 : 401, { "Content-Type": "application/json" }).end(JSON.stringify(body ?? { error: "unauthorized" }));
    return;
  }
  // CLI-111: a key made in the site flow.
  if (request.method === "POST" && path === "/api/account/keys") {
    response.writeHead(201, { "Content-Type": "application/json" }).end(JSON.stringify({ id: 2, name: "agent", key: "dalan_testkey123", created_at: "2026-11-28T00:00:00Z", expires_at: "2027-11-28T00:00:00Z", addresses: [] }));
    return;
  }
  // CLI-144: a bot made in the bot flow gets its first token; a replaced token of @mofidbot is a new one.
  if (request.method === "POST" && path === "/api/builder/bots") {
    let text = "";
    request.on("data", part => { text += part; });
    request.on("end", () => {
      const { username, name } = JSON.parse(text || "{}");
      response.writeHead(201, { "Content-Type": "application/json" }).end(JSON.stringify({ id: 7, username, name, token: "7:newbottoken" }));
    });
    return;
  }
  if (request.method === "POST" && path === "/api/builder/bots/4/token") {
    response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify({ id: 4, username: "mofidbot", name: "Mofid", token: "4:replacedtoken" }));
    return;
  }
  // REL-60: a QR-like picture for the bot's details.
  if (path === "/api/bots/4/qr") {
    response.writeHead(200, { "Content-Type": "image/svg+xml" }).end('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 4 4"><rect width="4" height="4" fill="#fff"/><rect width="2" height="2" fill="#000"/><rect x="2" y="2" width="2" height="2" fill="#000"/></svg>');
    return;
  }
  const haveConsole = /(?:^|; )console=(on|off)/.exec(request.headers.cookie ?? "")?.[1];
  if (path === "/api/sites" && haveConsole) {
    response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify(consoleSite(haveConsole === "on")));
    return;
  }
  const persona = /(?:^|; )persona=(member|admin|admin-no-totp)(?:;|$)/.exec(request.headers.cookie ?? "")?.[1];
  if (path === "/api/bots/4/status" && /(?:^|; )bot=offline(?:;|$)/.test(request.headers.cookie ?? "")) {
    response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify({ online: false, slow: false, last_seen: "2026-12-02T18:00:00Z" }));
    return;
  }
  if (path === "/api/me" && persona) {
    response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify({
      ...user, admin: persona !== "member", totp: persona === "admin", builder: persona === "member" ? "none" : "approved",
    }));
    return;
  }
  if (path === "/oauth/authorize" && request.method === "POST") {
    response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify({
      consent: { url: "https://mysite.example", name: user.name, username: user.username, scopes: ["profile"], ask_email: true, email: user.email },
    }));
    return;
  }
  // CLI-207, CLI-208: a saved setting, or its default back.
  const settingKey = /^\/api\/admin\/settings\/(.+)$/.exec(path)?.[1];
  if (settingKey) {
    let text = "";
    request.on("data", chunk => { text += chunk; });
    request.on("end", () => {
      const saved = savedSetting(decodeURIComponent(settingKey), request.method === "PUT" ? JSON.parse(text).value : null);
      response.writeHead(saved ? 200 : 404, { "Content-Type": "application/json" }).end(JSON.stringify(saved ?? { error: "setting_not_found" }));
    });
    return;
  }
  if (path.startsWith("/api/")) {
    let body = (/(^|; )console=1/.test(request.headers.cookie ?? "") ? consoleOwner[path] : undefined)
      ?? (/(^|; )full=1/.test(request.headers.cookie ?? "") ? full[path] : undefined) ?? answers[path] ?? visualAnswers[path];
    if (path === "/api/bots/by-username/missing") {
      response.writeHead(404, { "Content-Type": "application/json" }).end(JSON.stringify({ error: "bot_not_found" }));
      return;
    }
    // SITE-27, SITE-45: one page, like the server: newer than `after`, older than `before`, the newest `limit` of them.
    if (body?.requests) {
      const query = new URL(request.url, appOrigin).searchParams;
      const after = Number(query.get("after") ?? 0);
      const before = Number(query.get("before") ?? Infinity);
      const matching = body.requests.filter(each => each.id > after && each.id < before);
      const page = matching.slice(Math.max(0, matching.length - Number(query.get("limit") ?? 20)));
      body = { requests: page, older: page.length > 0 && body.requests[0].id < page[0].id };
    }
    response.writeHead(body ? 200 : 404, { "Content-Type": "application/json" }).end(JSON.stringify(body ?? {}));
    return;
  }
  const harness = ["/harness.html", "/dashboard.html", "/cropper.html"].includes(path);
  // CLI-101, CLI-26: a page of the app itself (the home page too); the spec answers its /api calls.
  const unavailable = path === "/missing-page";
  const gallery = path === "/design-system" && existsSync(join(dist, "design-system.js"));
  const app = gallery || unavailable || [
    "/", "/console", "/showcase", "/guide", "/guide/site", "/guide/domain", "/guide/console", "/guide/bot", "/guide/login",
    "/faq", "/about", "/contact", "/privacy", "/changelog", "/privacy-preferences", "/verify-email", "/revoke", "/oauth/authorize", "/dashboard",
  ].includes(path) || path.startsWith("/bots/") || path.startsWith("/dashboard/") || /^\/support(?:\/(?:verify|[0-9]+))?$/.test(path) || path.startsWith("/@");
  if (gallery) {
    const html = readFileSync(join(dist, "index.html"), "utf8")
      .replace('<script type="module" src="/main.js"></script>',
        '<meta name="dalan-design-system" content="development"><script type="module" src="/design-system.js"></script>');
    response.writeHead(200, { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store" }).end(html);
    return;
  }
  const file = harness ? join(here, path.slice(1)) : normalize(join(dist, app ? "index.html" : path));
  if (!file.startsWith(dist) && !harness || !existsSync(file) || statSync(file).isDirectory()) {
    response.writeHead(404).end();
    return;
  }
  // SEC-04: the icon editor's page has the app's own CSP (with its inline test script), so a blob: or data: picture fails here too.
  const csp = path === "/cropper.html" ? { "Content-Security-Policy": "default-src 'self'; script-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'" } : {};
  if (path === "/speech-worker.js") csp["Content-Security-Policy"] = "default-src 'none'; script-src 'wasm-unsafe-eval'; connect-src 'self'; frame-ancestors 'none'";
  if (path.startsWith("/@") || path === "/dashboard/bots/mofidbot") csp["Content-Security-Policy"] = pageCsp;
  response.writeHead(unavailable ? 404 : 200, { "Content-Type": types[extname(file)] ?? "application/octet-stream", ...csp }).end(readFileSync(file));
}).listen(appPort, "localhost");

// SEC-16, word for word: the file's script runs in an opaque origin and reaches nothing.
const viewHeaders = {
  "Content-Type": "text/html; charset=utf-8",
  "X-Content-Type-Options": "nosniff",
  "Referrer-Policy": "no-referrer",
  "Cache-Control": "private, no-store",
  "Content-Security-Policy": "sandbox allow-scripts allow-popups; default-src 'none'; script-src 'unsafe-inline' data: blob:; " +
    "style-src 'unsafe-inline' data: blob:; img-src data: blob:; font-src data:; media-src data: blob:; connect-src 'none'; " +
    `form-action 'none'; base-uri 'none'; frame-ancestors ${appOrigin}`,
};
const body = report({ appOrigin, fonts: [join(dist, "fonts/inter.woff2"), join(dist, "fonts/vazirmatn.woff2")], pictures: [join(dist, "icons/icon-512.png")] });

createServer((request, response) => {
  if (request.method === "GET" && new URL(request.url, "http://x").pathname === "/v/report") response.writeHead(200, viewHeaders).end(body);
  else response.writeHead(404).end();
}).listen(viewPort, "127.0.0.1");

console.log(`app ${appOrigin}, view http://127.0.0.1:${viewPort}, report ${(body.length / 1024 / 1024).toFixed(1)} MB`);
