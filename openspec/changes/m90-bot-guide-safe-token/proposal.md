# m90: the bot guide never stops a bot by surprise

## Why
The owner (2026-11-30, screenshots of `/guide/bot`): step 2 showed "Make a bot first" with **New bot**. While the bot
list loaded, the page drew itself again and put **New token** for the first bot (@mofidbot) in the same place. The
click hit it, the question was about an old token the owner never chose, and @mofidbot stopped at once. Steps 3 and 4
then showed @mofidbot, a bot the owner never picked.

## What changes
- CLI-144 (new): in step 2 of `/guide/bot` a builder makes a new bot on the page (username, name, Create bot) and sees
  its first token there; no other bot is touched. While the bot list loads, step 2 has no button. An existing bot is
  never chosen for the builder: "Use one of my bots" opens a list with no bot chosen. Only a chosen bot gets the red
  "Replace token" button, and its question names the bot.
- CLI-111: the bot flow scenario chooses @mofidbot first.
- Client: `client/src/setupGuides.ts` (`botFlow`), new texts in both languages.
- No new setting.
