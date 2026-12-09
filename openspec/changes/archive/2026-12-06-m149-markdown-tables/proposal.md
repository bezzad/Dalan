# m149: Markdown and tables in the Bot API

## Why
Owner (2026-12-06): bots send `parse_mode` "MarkdownV2" and "Markdown", but Dalan keeps that text raw (TG-25), so a
bot made for Telegram shows `*stars*` and `\.` to the user. Bots also want to show tables, which Telegram has not.

## What changes
- TG-25: "MarkdownV2" is parsed as Telegram does (bold, italic, underline, strikethrough, spoiler, code, pre with a
  language, text links, blockquote, expandable blockquote, `\` escapes). Bad markup gets 400
  "Bad Request: can't parse entities: …", like HTML. "Markdown" (legacy) follows Telegram's old rules. Both give the same
  text + entities as HTML, so stored messages and `Message.entities` stay one model.
- TG-25 (Dalan extension): a GitHub-style table in MarkdownV2 or Markdown, or `<table><tr><th>/<td>` in HTML, becomes a
  `table` entity. The message text keeps the table as plain lines, so a client that does not know `table` still reads it.
  A broken table stays text.
- REL-68 (new): the `table` entity in the core model (rows of cells, each cell a text with its own entities; column
  alignment). `POST /v1/messages` accepts it too.
- CLI-179 (new): the client draws a `table` as a real table: right-to-left aware, numbers and times kept left-to-right,
  scrolls sideways on a narrow screen, colours from the design system.
- llms.txt and the Bot API guide list the new parse modes and the table.

## New settings
- `Relay:MaxTableRows` (start 100), `Relay:MaxTableColumns` (start 20). Cell entities count in `Relay:MaxTextEntities`.

## Not changing
- HTML parse mode stays as it is, except the new table tags.
- No custom emoji and no mentions: as in HTML, `tg://` links keep only their text.
