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
