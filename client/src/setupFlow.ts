// CLI-111: what the bot and site setup flows show for each device and each library. Pure, so tests run without a browser.
// Every address comes from the public settings (rule 4); the agent and its Docker file come from Dalan itself (rule 7).
import { httpCommand, installCommands, loginCommand, serviceCommands } from "./appGuide.ts";

/** The devices an app can run on: cheap always-on boards and home servers first among equals (owner, 2026-11-28). */
export type Device = "linux" | "pi" | "windows" | "macos" | "docker" | "kiri";
export const devices: readonly Device[] = ["linux", "pi", "windows", "macos", "docker", "kiri"];

/** The device of this browser, as a first guess; the person can pick another. */
export function guessDevice(userAgent: string): Device {
  if (/Windows/i.test(userAgent)) return "windows";
  if (/Mac OS X|Macintosh/i.test(userAgent) && !/iPhone|iPad/i.test(userAgent)) return "macos";
  if (/aarch64|armv8|armv7/i.test(userAgent)) return "pi";
  return "linux";
}

export interface SiteCommands {
  /** Step 1: install the agent (Docker or Kiri: build its image from Dalan). */
  install: string;
  /** Step 2: log in once with the key. */
  login: string;
  /** Step 3: put the app online now. */
  run: string;
  /** Step 4: keep it online after a restart; null when the run command already does (Docker, Kiri). */
  keep: string | null;
}

/** CLI-111: the commands of the site flow for one device. `key` is the real key, or a placeholder. */
export function siteCommands(device: Device, site: string, tunnel: string, key: string, port: number, name: string): SiteCommands {
  const install = installCommands(site);
  if (device === "docker" || device === "kiri") {
    // CLI-129: Kiri runs the same image with the same flags; only the command name differs.
    const tool = device;
    return {
      install: `${tool} build -t dalan ${site}/agent.Dockerfile`,
      login: `${tool} run --rm -v dalan:/data dalan login ${key}${tunnel ? ` --server ${tunnel}` : ""}`,
      run: `${tool} run -d --name dalan --restart unless-stopped --network host -v dalan:/data dalan http ${port} --name ${name}`,
      keep: null,
    };
  }
  return {
    install: device === "windows" ? install.windows : install.unix,
    login: tunnel ? loginCommand(key, tunnel) : `dalan login ${key}`,
    run: httpCommand([{ port, name }]),
    keep: serviceCommands.install,
  };
}

/** CLI-146: a site name the server takes (SITE-02): a-z, 0-9 and -, at least 3, not starting or ending with -. */
export function siteName(name: string): boolean {
  return /^[a-z0-9][a-z0-9-]+[a-z0-9]$/.test(name);
}

/** A bot library: its language, the line that installs it, the code that points it at Dalan, and the line that runs it. */
export interface Sdk { id: string; name: string; language: string; install: string; file: string; code: string; run: string }

/** CLI-111: the libraries of the bot flow. Each reads the token from BOT_TOKEN and talks only to Dalan (CLI-38). */
export function sdks(api: string): Sdk[] {
  return [
    { id: "ptb", name: "python-telegram-bot", language: "Python", install: "pip install python-telegram-bot", file: "bot.py", run: "python bot.py", code: `import os
from telegram.ext import Application

app = (Application.builder().token(os.environ["BOT_TOKEN"])
       .base_url("${api}/bot")
       .base_file_url("${api}/file/bot")
       .build())
app.run_polling()` },
    { id: "aiogram", name: "aiogram", language: "Python", install: "pip install aiogram", file: "bot.py", run: "python bot.py", code: `import asyncio, os
from aiogram import Bot, Dispatcher
from aiogram.client.session.aiohttp import AiohttpSession
from aiogram.client.telegram import TelegramAPIServer

session = AiohttpSession(api=TelegramAPIServer.from_base("${api}"))
bot = Bot(os.environ["BOT_TOKEN"], session=session)
asyncio.run(Dispatcher().start_polling(bot))` },
    { id: "telebot", name: "pyTelegramBotAPI", language: "Python", install: "pip install pyTelegramBotAPI", file: "bot.py", run: "python bot.py", code: `import os, telebot
from telebot import apihelper

apihelper.API_URL = "${api}/bot{0}/{1}"
apihelper.FILE_URL = "${api}/file/bot{0}/{1}"
bot = telebot.TeleBot(os.environ["BOT_TOKEN"])
bot.infinity_polling()` },
    { id: "telegraf", name: "Telegraf", language: "Node.js", install: "npm install telegraf", file: "bot.js", run: "node bot.js", code: `const { Telegraf } = require("telegraf");

const bot = new Telegraf(process.env.BOT_TOKEN, { telegram: { apiRoot: "${api}" } });
bot.launch();` },
    { id: "grammy", name: "grammY", language: "Node.js", install: "npm install grammy", file: "bot.mjs", run: "node bot.mjs", code: `import { Bot } from "grammy";

const bot = new Bot(process.env.BOT_TOKEN, { client: { apiRoot: "${api}" } });
bot.start();` },
    { id: "ntba", name: "node-telegram-bot-api", language: "Node.js", install: "npm install node-telegram-bot-api", file: "bot.js", run: "node bot.js", code: `const TelegramBot = require("node-telegram-bot-api");

const bot = new TelegramBot(process.env.BOT_TOKEN, { polling: true, baseApiUrl: "${api}" });` },
    { id: "dotnet", name: "Telegram.Bot", language: ".NET", install: "dotnet add package Telegram.Bot", file: "Program.cs", run: "dotnet run", code: `using Telegram.Bot;

var token = Environment.GetEnvironmentVariable("BOT_TOKEN")!;
var bot = new TelegramBotClient(new TelegramBotClientOptions(token, baseUrl: "${api}"));` },
  ];
}

/** CLI-111: the token goes in BOT_TOKEN, in the terminal that runs the bot. */
export function tokenCommands(token: string): { unix: string; windows: string } {
  return { unix: `export BOT_TOKEN=${token}`, windows: `$env:BOT_TOKEN="${token}"` };
}

/** CLI-111: the secret in a command is shown as dots until the eye is pressed; Copy always takes the real one. */
export function masked(command: string, secret: string): string {
  return secret === "" ? command : command.split(secret).join("•".repeat(24));
}

/**
 * CLI-148: keeps the bot running on Linux after a restart or a log out, with the token outside the code. `token` is the
 * real token or `<token>`; the start line is the chosen library's run line (systemd wants a full path, so through env).
 */
export function botService(token: string, run: string): string {
  const start = run.replace(/^python /, "python3 ");
  return `mkdir -p ~/.config/systemd/user
echo "BOT_TOKEN=${token}" > ~/.config/my-bot.env && chmod 600 ~/.config/my-bot.env
cat > ~/.config/systemd/user/my-bot.service <<'EOF'
[Service]
WorkingDirectory=%h/my-bot
EnvironmentFile=%h/.config/my-bot.env
ExecStart=/usr/bin/env ${start}
Restart=always

[Install]
WantedBy=default.target
EOF
systemctl --user enable --now my-bot
loginctl enable-linger "$USER"
journalctl --user -u my-bot -f`;
}

/** CLI-149: the access key goes in DALAN_KEY, in the terminal where the agent is set up. */
export function keyCommands(key: string): { unix: string; windows: string } {
  return { unix: `export DALAN_KEY=${key}`, windows: `$env:DALAN_KEY="${key}"` };
}

/** CLI-147: the part made for one choice; a new choice makes it again, the same choice gives the same part back. */
export function follower<T>(make: (key: string) => T): (key: string) => T {
  let last: { key: string; made: T } | null = null;
  return key => {
    if (last?.key !== key) last = { key, made: make(key) };
    return last.made;
  };
}

export type GuideKind = "bot" | "site";
export type GuideMode = "steps" | "ai";

/** CLI-147, CLI-149, CLI-150: a guide's address, with the bot or site to choose and the AI mode. */
export function guidePath(kind: GuideKind, options: { name?: string | null; mode?: GuideMode } = {}): string {
  const query = new URLSearchParams();
  if (options.name) query.set(kind, options.name);
  if (options.mode === "ai") query.set("mode", "ai");
  const text = query.toString();
  return `/guide/${kind}${text ? `?${text}` : ""}`;
}

/** CLI-147, CLI-149: what a guide's address asks for: a bot or site by name, and the mode. */
export function guideQuery(kind: GuideKind, search: string): { name: string | null; mode: GuideMode } {
  const query = new URLSearchParams(search);
  const name = query.get(kind)?.trim().replace(/^@/, "").toLowerCase() || null;
  return { name, mode: query.get("mode") === "ai" ? "ai" : "steps" };
}

/**
 * CLI-149: the ready prompt for one bot. It names the bot and the addresses (ADM-15) and says where the token is; it
 * never holds the token (CLI-30): an AI chat keeps what it is given.
 */
export function botPrompt(lang: "fa" | "en", site: string, botApi: string, username: string): string {
  return lang === "fa" ? `بات تلگرامی ‎@${username} من را به دالان وصل کن. دالان پیام‌ها را میان کاربران و بات روی کامپیوتر من جابه‌جا می‌کند. کامپیوتر من IP عمومی ندارد، پس بات فقط با getUpdates (long polling) کار می‌کند، نه webhook.
اول این صفحه را بخوان: ${site}/llms.txt
- آدرس Bot API دالان: ${botApi} (به جای آدرس تلگرام)
- توکن در متغیر محیطی BOT_TOKEN است. آن را از همان‌جا بخوان و هرگز در کد یا مخزن ننویس.
- اگر پروژه هنوز بات ندارد، یک بات ساده بنویس. اگر دارد، فقط آدرس سرور را عوض کن.
- بات را اجرا کن و بگو چطور بعد از روشن شدن دوباره‌ی کامپیوتر هم روشن بماند.` : `Connect my Telegram bot @${username} to Dalan. Dalan passes messages between users and the bot on my computer. My computer has no public IP, so the bot only polls with getUpdates, with no webhook.
First read: ${site}/llms.txt
- Dalan's Bot API address: ${botApi} (in place of Telegram's address)
- The token is in the BOT_TOKEN environment variable. Read it from there, and never write it in the code or the repository.
- If the project has no bot yet, write a small one. If it has one, change only the server address.
- Run the bot, then tell me how to keep it running after the computer restarts.`;
}

/**
 * CLI-149: the ready prompt for one site: the agent's steps (CLI-111) with the key from DALAN_KEY, never the key itself.
 * `tunnel` is the agent's server (Sites:TunnelUrl), or empty when it is the site itself.
 */
export function sitePrompt(lang: "fa" | "en", site: string, tunnel: string, address: string, name: string): string {
  const server = tunnel ? ` --server ${tunnel}` : "";
  const install = installCommands(site);
  return lang === "fa" ? `برنامه‌ی تحت وب من را با دالان در آدرس ${address} در دسترس همه قرار بده. دالان به برنامه‌ای که روی کامپیوتری بدون IP عمومی اجرا می‌شود یک آدرس ثابت می‌دهد.
اول این صفحه را بخوان: ${site}/llms.txt
۱. برنامه‌ی دالان را نصب کن: ${install.unix} (در PowerShell ویندوز: ${install.windows})
۲. یک بار با کلید دسترسی وارد شو. کلید در متغیر محیطی DALAN_KEY است: dalan login "$DALAN_KEY"${server} (در PowerShell: dalan login $env:DALAN_KEY${server}). کلید را هرگز در کد یا مخزن ننویس.
۳. پورتی را که برنامه‌ی من روی آن کار می‌کند پیدا کن، برنامه را اجرا کن و بعد این را اجرا کن: dalan http <port> --name ${name}
۴. برای اینکه بعد از روشن شدن دوباره‌ی کامپیوتر هم در دسترس بماند: dalan service install و برای بررسی: dalan status` : `Put my web app online with Dalan, at ${address}. Dalan gives an app on a computer with no public IP a fixed address.
First read: ${site}/llms.txt
1. Install the Dalan agent: ${install.unix} (in Windows PowerShell: ${install.windows})
2. Log in once with the access key. The key is in the DALAN_KEY environment variable: dalan login "$DALAN_KEY"${server} (in PowerShell: dalan login $env:DALAN_KEY${server}). Never write the key in the code or the repository.
3. Find the port my app listens on, start the app, then run: dalan http <port> --name ${name}
4. Keep it online after the computer restarts: dalan service install, and check it with: dalan status`;
}
