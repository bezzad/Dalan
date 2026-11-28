# m50: the dashboard lists things; the guides stay public

## Why
The owner (2026-11-28, screenshots of a bot's page and of ngrok's dashboard): a bot's page shows "Run your bot" with
three tabs of setup steps. Install and run guides do not belong in the dashboard: a bot or app in the list is already
set up. ngrok shows an empty list as one block (icon, title, a short paragraph, "New …" and "Documentation"), and a
full list with the same two actions, never the steps themselves.

## What changes
- CLI-109 (new): My bots, My apps and Access keys: "New …" (primary, with a plus) and "Documentation" (a menu of the
  public guides and `/llms.txt`); with nothing in the list, one empty state with both. No guide, commands or code
  samples on a dashboard page.
- CLI-49: a bot's page loses its run guide (Telegram bot, CLI, MCP tabs); the title row has Documentation; the token
  card links to the bot guide.
- CLI-39: My apps loses its five-step guide. "New app" opens a form (name, port) that reserves the name and then shows
  the one `dalan http` command for it.
- CLI-24, CLI-30, CLI-38: the empty states and "New …" buttons; the bot page no longer has guide steps.
- docs/UI.md: a "List pages" part with these rules.
- Only the client; no server change and no new setting.
