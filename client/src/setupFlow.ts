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
  /** Step 4: keep it online after a restart; null when startup is managed by the container engine. */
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
from telegram.ext import Application, CommandHandler

app = (Application.builder().token(os.environ["BOT_TOKEN"])
       .base_url("${api}/bot")
       .base_file_url("${api}/file/bot")
       .build())
async def start(update, context):
    await update.message.reply_text("Dalan bot is ready.")

app.add_handler(CommandHandler("start", start))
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

/** CLI-178: run the existing web app under its own user unit if it has no service already. */
export const webServiceExample = `# ~/.config/systemd/user/my-site.service
[Service]
WorkingDirectory=%h/my-site
ExecStart=/usr/bin/python3 -m http.server 3000 --bind 127.0.0.1
Restart=always
RestartSec=5

[Install]
WantedBy=default.target`;

export const webServiceStart = `systemctl --user daemon-reload
systemctl --user enable --now my-site.service
systemctl --user is-enabled my-site.service
systemctl --user is-active my-site.service`;

export const enableLinger = 'sudo loginctl enable-linger "$(id -un)"';

/** CLI-148: read the token from the terminal without echoing it, and keep an existing private file on reruns. */
export const botSecretSetup = String.raw`bash <<'DALAN_BOT_ENV'
set -euC
umask 077
dir="$HOME/.config"
file="$dir/my-bot.env"
mkdir -p "$dir"
if [ -e "$file" ]; then
  chmod 600 "$file"
else
  read -rsp 'Bot token: ' token </dev/tty
  printf '\n' >/dev/tty
  test -n "$token"
  printf 'BOT_TOKEN=%s\n' "$token" > "$file"
fi
DALAN_BOT_ENV`;

/** CLI-148: the unit refers to the private file and uses the chosen library's start command. */
export function botService(run: string): string {
  const start = run.replace(/^python /, "python3 ");
  return `mkdir -p ~/.config/systemd/user
cat > ~/.config/systemd/user/my-bot.service <<'EOF'
[Service]
WorkingDirectory=%h/my-bot
EnvironmentFile=%h/.config/my-bot.env
ExecStart=/usr/bin/env ${start}
Restart=always
RestartSec=5

[Install]
WantedBy=default.target
EOF
systemctl --user daemon-reload &&
systemctl --user enable my-bot.service &&
systemctl --user restart my-bot.service`;
}

export const botServiceCheck = String.raw`test "$(systemctl --user is-enabled my-bot.service)" = enabled &&
systemctl --user is-active my-bot.service &&
test "$(loginctl show-user "$(id -un)" --property=Linger --value)" = yes &&
printf '%s\n' 'Bot service ready for boot without login'`;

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
- بات را اجرا کن. در لینوکس سرویس یا کانتینر قبلی را به کار ببر یا یک سرویس کاربر با فرمان واقعی اجرا بساز. توکن را از فایل خصوصی بخوان و آن را در واحد سرویس یا گزارش چاپ نکن. وضعیت اجرای سرویس و linger را بررسی کن. پس از ری‌استارت، پیش از ورود به دستگاه میزبان، از دستگاه دیگری یکی از قابلیت‌های بات را امتحان کن.` : `Connect my Telegram bot @${username} to Dalan. Dalan passes messages between users and the bot on my computer. My computer has no public IP, so the bot only polls with getUpdates, with no webhook.
First read: ${site}/llms.txt
- Dalan's Bot API address: ${botApi} (in place of Telegram's address)
- The token is in the BOT_TOKEN environment variable. Read it from there, and never write it in the code or the repository.
- If the project has no bot yet, write a small one. If it has one, change only the server address.
- Run the bot. On Linux, reuse its existing service or container, or create a user service with its real start command. Read the token from a private file and keep it out of the service unit and logs. Verify service activity and linger. After reboot, test a real bot feature from another device before logging in to the host.`;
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
۴. برای شروع خودکار در لینوکس، هم سرویس Agent و هم خود برنامه را تنظیم کن. برای Agent از dalan service install و dalan service status استفاده کن. سرویس یا کانتینر قبلی برنامه را به کار ببر یا سرویس کاربر با فرمان واقعی اجرا بساز. پس از ری‌استارت و پیش از ورود به دستگاه میزبان، پاسخ آدرس عمومی را از دستگاه دیگری بررسی کن.` : `Put my web app online with Dalan, at ${address}. Dalan gives an app on a computer with no public IP a fixed address.
First read: ${site}/llms.txt
1. Install the Dalan agent: ${install.unix} (in Windows PowerShell: ${install.windows})
2. Log in once with the access key. The key is in the DALAN_KEY environment variable: dalan login "$DALAN_KEY"${server} (in PowerShell: dalan login $env:DALAN_KEY${server}). Never write the key in the code or the repository.
3. Find the port my app listens on, start the app, then run: dalan http <port> --name ${name}
4. On Linux, configure both the Agent and the app to start at boot. Run dalan service install and verify it with dalan service status. Reuse the app's existing service or container, or create a user service using its real start command. After reboot, check the response at the public URL from another device before logging in to the host.`;
}
