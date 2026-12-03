// Rules: CLI-38, CLI-65, CLI-111, CLI-135, CLI-146
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";
import { pageFor } from "../src/pages.ts";
import { devices, guessDevice, masked, sdks, siteCommands, siteName, tokenCommands } from "../src/setupFlow.ts";

test("CLI-38 CLI-111 every library points at Dalan, never at Telegram, and reads the token from BOT_TOKEN", () => {
  const libraries = sdks("https://api.example.ir");
  assert.deepEqual(libraries.map(each => each.name),
    ["python-telegram-bot", "aiogram", "pyTelegramBotAPI", "Telegraf", "grammY", "node-telegram-bot-api", "Telegram.Bot"]);
  assert.deepEqual([...new Set(libraries.map(each => each.language))], ["Python", "Node.js", ".NET"]);
  for (const each of libraries) {
    assert.ok(each.code.includes("https://api.example.ir"), each.name);
    assert.doesNotMatch(each.code, /api\.telegram\.org/);
    assert.match(each.code, /BOT_TOKEN/, `${each.name} reads BOT_TOKEN`);
    assert.match(each.install, /^(pip install|npm install|dotnet add package) /);
    assert.ok(each.run.length > 0 && each.file.length > 0);
  }
});

test("CLI-38 the bot guide says a Telegram bot keeps its code: only the address and the token change", () => {
  for (const lang of ["fa", "en"] as const) {
    const note = texts[lang].telegramMoveNote;
    assert.match(note, /\{api\}/, lang);
    assert.match(note, lang === "fa" ? /تلگرام/ : /Telegram/);
    assert.match(note, lang === "fa" ? /توکن دالان/ : /Dalan token/);
  }
  const flow = readFileSync(new URL("../src/setupGuides.ts", import.meta.url), "utf8");
  assert.match(flow, /t\("telegramMoveNote"\)\.replace\("\{api\}", numbers\.bot_api_url\)/);
});

test("CLI-111 the site flow has one install line per device, from Dalan's own site", () => {
  assert.deepEqual([...devices], ["linux", "pi", "windows", "macos", "docker", "kiri"]);
  const site = "https://example.ir";
  const tunnel = "https://tunnel.example.ir";
  for (const device of ["linux", "pi", "macos"] as const) {
    const c = siteCommands(device, site, tunnel, "dalan_k", 3000, "mysite");
    assert.equal(c.install, "curl -fsSL https://example.ir/install.sh | sh", device);
    assert.equal(c.login, "dalan login dalan_k --server https://tunnel.example.ir");
    assert.equal(c.run, "dalan http 3000 --name mysite");
    assert.equal(c.keep, "dalan service install");
  }
  assert.equal(siteCommands("windows", site, tunnel, "k", 3000, "mysite").install, "irm https://example.ir/install.ps1 | iex");
  const docker = siteCommands("docker", site, tunnel, "dalan_k", 8080, "shop");
  assert.equal(docker.install, "docker build -t dalan https://example.ir/agent.Dockerfile");
  assert.equal(docker.login, "docker run --rm -v dalan:/data dalan login dalan_k --server https://tunnel.example.ir");
  assert.match(docker.run, /--restart unless-stopped --network host -v dalan:\/data dalan http 8080 --name shop$/);
  assert.equal(docker.keep, null, "Docker's restart policy keeps it online");
  for (const device of devices) {
    assert.doesNotMatch(JSON.stringify(siteCommands(device, site, tunnel, "k", 3000, "mysite")), /docker\.io|ghcr\.io|github\.com/, device);
  }
});

test("CLI-129 Kiri runs the same image as Docker, with the kiri command", () => {
  const kiri = siteCommands("kiri", "https://example.ir", "https://tunnel.example.ir", "dalan_k", 8080, "shop");
  assert.equal(kiri.install, "kiri build -t dalan https://example.ir/agent.Dockerfile");
  assert.equal(kiri.login, "kiri run --rm -v dalan:/data dalan login dalan_k --server https://tunnel.example.ir");
  assert.equal(kiri.run, "kiri run -d --name dalan --restart unless-stopped --network host -v dalan:/data dalan http 8080 --name shop");
  assert.equal(kiri.keep, null, "Kiri keeps Docker's restart policy");
  assert.equal(kiri.run.replace(/^kiri/, "docker"), siteCommands("docker", "https://example.ir", "https://tunnel.example.ir", "dalan_k", 8080, "shop").run);
});

test("CLI-111 the device is guessed from the browser, and Linux when unsure", () => {
  assert.equal(guessDevice("Mozilla/5.0 (Windows NT 10.0; Win64; x64)"), "windows");
  assert.equal(guessDevice("Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0)"), "macos");
  assert.equal(guessDevice("Mozilla/5.0 (X11; Linux aarch64)"), "pi");
  assert.equal(guessDevice("Mozilla/5.0 (X11; Linux x86_64)"), "linux");
  assert.equal(guessDevice("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)"), "linux");
});

test("CLI-111 a secret shows as dots until the eye is pressed; the token goes in BOT_TOKEN", () => {
  assert.equal(masked("dalan login dalan_abc --server x", "dalan_abc"), `dalan login ${"•".repeat(24)} --server x`);
  assert.equal(masked("dalan status", ""), "dalan status");
  assert.deepEqual(tokenCommands("7:Xy"), { unix: "export BOT_TOKEN=7:Xy", windows: "$env:BOT_TOKEN=\"7:Xy\"" });
});

test("CLI-38 the guide asks for a plan first, and opens for a visitor and a logged-in user", () => {
  for (const loggedIn of [false, true]) {
    assert.equal(pageFor("/guide", loggedIn), "guide");
    assert.equal(pageFor("/guide/bot", loggedIn), "guideBot");
    assert.equal(pageFor("/guide/site", loggedIn), "guideSite");
    assert.equal(pageFor("/guide/other", loggedIn), "notFound");
  }
});

test("CLI-65 the key is made in the site flow's own step, not in a modal (CLI-111 takes its place)", async () => {
  const { readFileSync, existsSync } = await import("node:fs");
  assert.equal(existsSync(new URL("../src/keyModal.ts", import.meta.url)), false);
  const flow = readFileSync(new URL("../src/setupGuides.ts", import.meta.url), "utf8");
  assert.match(flow, /api\.makeKey\(/);
  assert.match(flow, /command\(c\.login, t, key\)/);
  assert.doesNotMatch(flow, /showModal/);
});

test("CLI-135 the system of the visitor is chosen first", () => {
  assert.equal(guessDevice("Mozilla/5.0 (Windows NT 10.0; Win64; x64)"), "windows");
  assert.equal(guessDevice("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)"), "macos");
  assert.equal(guessDevice("Mozilla/5.0 (X11; Linux x86_64)"), "linux");
  assert.equal(guessDevice("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)"), "linux");
});

test("CLI-135 every system of the site guide and the install line has its own mark, so no \"…\" is left", async () => {
  const { deviceMark } = await import("../src/osPicker.ts");
  for (const device of devices) assert.ok(deviceMark[device], `${device} has a mark`);
  assert.equal(deviceMark.kiri, "kiri");
});

test("CLI-146 a name goes in the run command only when the server takes it (SITE-02)", () => {
  for (const good of ["shop", "my-app", "a1b", "levelwise"]) assert.ok(siteName(good), good);
  for (const bad of ["", "ab", "-x", "x-", "a_b", "My", "a b"]) assert.ok(!siteName(bad), bad);
});
