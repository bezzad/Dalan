# m103: the console icon in the chat, only for the bot's builder (console prerequisite 1.3)

## Why
The owner opens the Dalan console (m100) from the chat of a private bot linked to the PC's site (REL-64, REL-65).
Nobody else may see the icon or learn the link.

## What changes
- REL-67: `GET /api/bots/by-username/{username}` (REL-13) also has `console_url`, the linked site's address, only when the
  caller is the bot's builder, the bot is private and the site is still the builder's; else no such field.
- CLI-153 (from m100, now with its test): the chat header shows a console icon when `console_url` is there; a press
  opens it in a new page. No icon for anyone else.
- No new setting, no data change.
