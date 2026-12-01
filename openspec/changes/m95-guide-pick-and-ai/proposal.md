# m95: the guides pick or make a bot or site, fill every command, and build with AI

## Why
The owner (2026-12-01): in the guides a builder should see their bots or sites first, pick one, or add a new one with a
button and get its token; once a token exists, every command after it should hold it. The AI way of building should
show in the bot and site guides and from My bots and My apps. Today step 2 of `/guide/bot` hides the bots behind
"Use one of my bots", step 3 of `/guide/site` has a dropdown, step 5 of the bot guide still says `<token>` and always
runs `python3 bot.py`, and the AI prompt is only on Access keys.

## What changes
- CLI-147 (new): one list "pick or make" in both guides: the builder's bots (sites) and a last row "New bot"
  ("New app"), none chosen; with none, the form at once. `?bot=` and `?site=` choose one when the page opens.
- CLI-148 (new): a token or key fills every later command (the "Keep it running" file too, its start line from the
  chosen library). A token shown on a bot's page reaches the guide opened from there, in memory only.
- CLI-149 (new): a switch "Step by step | With AI" on both guides (`?mode=ai`). With AI: pick or make, then the
  token (key) line and a ready prompt for this bot (site), then the waiting box. The prompt never holds a token or
  key: it says the token is in `BOT_TOKEN` (the key in `DALAN_KEY`). Owner agreed 2026-12-01.
- CLI-150 (new): My bots and My apps get "With AI" beside "New …"; a bot's page and an app's page get a "Run it" card
  with "Step by step" and "With AI", which open the guide with that bot or app chosen. No prompt or steps there.
- CLI-63 (modified): a login from a guide comes back to the same guide address with its query.
- CLI-110, CLI-140, CLI-144, CLI-146 (modified) to match.
- Client only: `setupGuides.ts`, `setupFlow.ts`, `flow.ts`, `guide.ts`, `builder.ts`, `apps.ts`, `appPage.ts`,
  `listPage.ts`, `next.ts`, texts in both languages, `app.css`; docs/UI.md and docs/PAGES.md.
- No new setting.
