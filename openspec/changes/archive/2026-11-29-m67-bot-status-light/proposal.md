# m67: a status light on the bot's icon

## Why
The owner (2026-11-29): show a nice light at the right of the bot's icon: red when the bot's home computer is
offline, orange when it is slow, green when it is OK.

## What changes
- REL-33 (changed): the status also has `slow` (REL-61).
- REL-61 (new): a bot is slow while it is online but answers late: no get-updates
  call runs and the last one ended more than `Relay:BotSlowSeconds` (start 10) ago, or the gap between its last two
  calls was longer than that. A gap of `BotOnlineSeconds` or more is a return from offline, not slow. Every answer
  with `online` (the status, REL-14 list, the builder's bots) has `slow` beside it.
- CLI-128 (new): a round light on the bot's icon, at its bottom right in both directions: green (online), orange
  (slow), red (offline). It has the words as its label. It is in the chat header, the chat list, My bots and the
  bot's page; the chat header, the chat list and My bots ask again every `status_refresh_seconds`.
- New setting: `Relay:BotSlowSeconds` (start 10, 2 to 600 seconds).
