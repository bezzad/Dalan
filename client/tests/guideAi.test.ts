// Rules: CLI-63, CLI-147, CLI-148, CLI-149, CLI-150
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";
import { loginTarget } from "../src/next.ts";
import { botPrompt, botSecretSetup, botService, botServiceCheck, follower, guidePath, guideQuery, keyCommands, sdks, sitePrompt } from "../src/setupFlow.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");

test("CLI-148 CLI-178 the bot unit reads a private token file and boot checks require linger", () => {
  const file = botService("node bot.mjs");
  assert.doesNotMatch(file, /BOT_TOKEN=/);
  assert.match(file, /^EnvironmentFile=%h\/\.config\/my-bot.env$/m);
  assert.match(file, /^ExecStart=\/usr\/bin\/env node bot.mjs$/m);
  assert.match(botService("python bot.py"), /^ExecStart=\/usr\/bin\/env python3 bot\.py$/m);
  assert.match(botService("dotnet run"), /^ExecStart=\/usr\/bin\/env dotnet run$/m);
  assert.match(botSecretSetup, /umask 077/);
  assert.match(botSecretSetup, /read -rsp .*<\/dev\/tty/);
  assert.ok(botSecretSetup.includes(String.raw`printf 'BOT_TOKEN=%s\n'`));
  assert.match(botServiceCheck, /is-enabled[\s\S]*is-active[\s\S]*--property=Linger --value/);
  assert.ok(botServiceCheck.includes(String.raw`printf '%s\n'`));
});

test("CLI-149 the key goes in DALAN_KEY", () => {
  assert.deepEqual(keyCommands("dalan_k"), { unix: "export DALAN_KEY=dalan_k", windows: "$env:DALAN_KEY=\"dalan_k\"" });
});

test("CLI-149 the bot prompt names the bot, the addresses and BOT_TOKEN, never a token", () => {
  for (const lang of ["fa", "en"] as const) {
    const text = botPrompt(lang, "https://dalanet.ir", "https://api.dalanet.ir", "mofidbot");
    for (const part of ["@mofidbot", "https://dalanet.ir/llms.txt", "https://api.dalanet.ir", "BOT_TOKEN"]) assert.ok(text.includes(part), `${lang} ${part}`);
    assert.doesNotMatch(text, /api\.telegram\.org|\d+:[A-Za-z0-9_-]{10,}/, lang);
  }
});

test("CLI-149 the site prompt names the address, the agent's commands and DALAN_KEY, never a key", () => {
  for (const lang of ["fa", "en"] as const) {
    const text = sitePrompt(lang, "https://dalanet.ir", "https://tunnel.dalanet.ir", "https://mysite.dalans.ir", "mysite");
    for (const part of ["https://mysite.dalans.ir", "https://dalanet.ir/llms.txt", "https://dalanet.ir/install.sh", "DALAN_KEY",
      "--server https://tunnel.dalanet.ir", "--name mysite", "dalan service install"]) assert.ok(text.includes(part), `${lang} ${part}`);
    assert.doesNotMatch(text, /dalan_[a-z0-9]{6,}/, lang);
  }
  assert.doesNotMatch(sitePrompt("en", "https://dalanet.ir", "", "https://a.dalans.ir", "a"), /--server/);
});

test("CLI-147 CLI-149 CLI-150 the guide address carries the bot or site and the mode", () => {
  assert.equal(guidePath("bot"), "/guide/bot");
  assert.equal(guidePath("bot", { mode: "ai" }), "/guide/bot?mode=ai");
  assert.equal(guidePath("bot", { name: "mofidbot" }), "/guide/bot?bot=mofidbot");
  assert.equal(guidePath("site", { name: "mysite", mode: "ai" }), "/guide/site?site=mysite&mode=ai");
  assert.deepEqual(guideQuery("bot", "?bot=@MofidBot&mode=ai"), { name: "mofidbot", mode: "ai" });
  assert.deepEqual(guideQuery("site", "?bot=x"), { name: null, mode: "steps" });
  assert.deepEqual(guideQuery("site", "?mode=other"), { name: null, mode: "steps" });
});

test("CLI-63 a login from a guide comes back with its query; any other address as before", () => {
  assert.equal(loginTarget("/guide/bot", "?mode=ai", null), "/guide/bot?mode=ai");
  assert.equal(loginTarget("/guide/site", "?site=a&mode=ai", null), "/guide/site?site=a&mode=ai");
  assert.equal(loginTarget("/guide/bot", "?next=/apps", null), "/apps");
  assert.equal(loginTarget("/bots", "?x=1", null), "/bots");
});

test("CLI-150 the dashboard links to the AI guide and shows no prompt or steps", () => {
  for (const file of ["../src/builder.ts", "../src/apps.ts", "../src/appPage.ts"]) {
    const code = source(file);
    assert.match(code, /guidePath\(/, file);
    assert.doesNotMatch(code, /botPrompt|sitePrompt|readyPrompt|botService/, file);
  }
  for (const lang of ["fa", "en"] as const) {
    for (const key of ["withAi", "stepByStep", "runIt", "runItNote", "aiStepPrompt", "aiPromptNote", "aiChooseFirst", "aiKeyNote", "aiStepWait", "guideMode"] as const) {
      assert.ok(texts[lang][key].length > 0, `${lang} ${key}`);
    }
  }
});

test("CLI-147 the waiting box follows the chosen bot: another bot gets a new box", () => {
  const made: string[] = [];
  const live = follower(id => {
    made.push(id);
    return { id };
  });
  const first = live("1");
  assert.equal(live("1"), first, "a redraw keeps the same box, so its polling goes on");
  const second = live("2");
  assert.notEqual(second, first, "another bot never keeps the old bot's online box");
  assert.equal(second.id, "2");
  assert.notEqual(live("1"), first, "back to the first bot, it is asked again");
  assert.deepEqual(made, ["1", "2", "1"]);
  assert.match(source("../src/setupGuides.ts"), /const live = follower\(id => waiting\(t\("waitingBot"\)/);
});
