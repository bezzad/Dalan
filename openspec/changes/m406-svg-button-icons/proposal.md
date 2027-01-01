# m406: a bot sends its own SVG on a button

Status: plan only

## Why
Today (m404) a button icon is a name. The builder first uploads the picture in the panel, the server draws a PNG, and a bot has at most 50.
The owner ordered another way (2027-01-01): the icon belongs to the bot and travels like the button's text. **Final acceptance: a developer
downloads an SVG from Lucide, puts it in the project folder and uses it on a button, with no other step.**

## What Changes
- `icon` on a button takes the SVG text itself. It works on inline and reply keyboards, in sends, file sends and edits, on both APIs.
- An SVG used many times may be written once in `icons` of the same call; buttons then name its key.
- No upload, name to register, key, address or panel. A bot has no limit on the number of icons. Two size limits are admin settings.
- The server checks only type and size, and keeps each different SVG once in the message.
- The chat cleans the SVG, draws it as an isolated picture, follows the button's text colour for `currentColor`, keeps a logo's own
  colours, and shows the button's text when the SVG is broken or not safe.
- An `icon` with no drawing in the call (an old name too) is not an error: the button shows its text.
- **BREAKING (after the last step)**: icons uploaded by m404 stop showing; those buttons show their text. Removed: the builder calls, the
  panel card, the picture addresses, the saved-pictures cache, the converter and its units, and eight settings.

Not in this change: icons in message text, a ready icon set, an SVG by address, PNG files as an icon, dropping the old table.

## Capabilities
### New Capabilities
None.

### Modified Capabilities
- `relay`: REL-82 to REL-88 (new); REL-33, REL-79; REL-77, REL-78, REL-80, REL-81 removed
- `telegram`: TG-32 (new); TG-31
- `security`: SEC-20, SEC-21 (new); SEC-04; SEC-17, SEC-18, SEC-19 removed
- `client`: CLI-232 to CLI-236 (new); CLI-06, CLI-229; CLI-227, CLI-228, CLI-231 removed
- `operations`: OPS-31 (new); OPS-30 removed

## Impact
Relay (contracts, `Chats`, `BotApi`, `ClientApi`), the Telegram adapter, one word in the page's CSP, the chat, `sw.js`, the settings
catalog, `deploy/` and the docs. No NuGet or npm package, no new table. A bot that sends no icon gets and sends the same JSON as today.
ArcaneBot: if it sends names today, it must send its SVG files instead; until then its buttons show their text.
