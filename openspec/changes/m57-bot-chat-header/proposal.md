# m57: a quiet bot chat header, the bot's details, and a lined-up message bar

## Why
The owner (2026-11-28, phone screenshot): the chat header is too full. Like Telegram, it should show only the bot's
icon and name; `@username` and the status are details, shown when the user presses the bot (with sharing and a QR
code). The buttons beside the message box sit lower than its middle; they must line up with it.

## What changes
- CLI-45 (changed): the header is the bot's icon and name only, then search, the bell, the user menu and the Dalan
  mark. The theme switch moves into the user menu of the chat page (a line before Log out).
- CLI-19 (changed): the status is shown in the bot's details, not in the header.
- CLI-115 (new): a press on the bot's icon or name opens the bot's details: big icon, name, `@username` and status,
  the QR code of the bot's link, the link with Copy, and Share where the device can share.
- CLI-116 (new): one line of text and every button beside it are the same height (`--compose-row`, 44px), so the
  buttons sit in the middle of the box; when the box grows they stay at its bottom.
- REL-60 (new): `GET /api/bots/{id}/qr` gives the QR code of `{Admin:SiteUrl}/@username` as SVG, made on the server.
- docs/UI.md: the chat header and the message bar.
- No new setting: the link uses `Admin:SiteUrl`; the row height is a style token.
