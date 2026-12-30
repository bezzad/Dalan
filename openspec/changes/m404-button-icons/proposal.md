# m404: a bot's own icons on its buttons

Status: plan only

## Why
A bot decorates its buttons with emoji only. The owner approved Custom Bot Icons (2026-12-30): the builder uploads small SVG or PNG
icons for a bot, gives each a name, and the bot writes `{"text": "Pull Requests", "icon": "github"}` on a button.

## What Changes
- On a bot's page the builder adds, replaces, renames and removes button icons: SVG or PNG, at most 50 for a bot and 50 KB a file.
- An inline or reply button may have `icon` (a name of that bot) and `icon_only`. `text` stays required: it is the name for screen
  readers, the text a reply button sends, and what shows when the icon is missing. Both doors take the two fields.
- An icon follows the button's text colour (light, dark, coloured buttons) or keeps its own colours.
- A message keeps only the name. A replaced icon changes on old messages too; a removed one leaves the text.
- The server never gives out the uploaded file. It checks it, writes a clean SVG itself, and a locked `rsvg-convert` draws a PNG.
- Pictures have an address that never changes its content, so the browser keeps them and shows them with no network.
- A bot that does not use the new fields gets and sends the same JSON as today.

Not in this change: icons inside message text, a dark file for an icon, upload by the bot's token or by MCP, a shared icon library.

## Capabilities
### Modified Capabilities
- `relay`: REL-77 to REL-81 (new); REL-17, REL-20, REL-33
- `telegram`: TG-31 (new); TG-08, TG-14
- `security`: SEC-17, SEC-18, SEC-19 (new)
- `operations`: OPS-30 (new); OPS-27
- `client`: CLI-227 to CLI-231 (new)

## Impact
Relay (contracts, `Buttons`, `Chats`, `BotApi`, `ClientApi`, `Builder`, one migration), the Telegram adapter, the settings catalog, the
chat and the bot's page, the service worker, and `deploy/` (one Ubuntu package, one socket and one service unit). No NuGet or npm package.
Other repositories: nothing breaks and nothing must change. See `design.md` section 10.
