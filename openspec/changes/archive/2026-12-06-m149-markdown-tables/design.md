# Design

## Context
Telegram Bot API "Formatting options" (MarkdownV2, Markdown, HTML). HTML is already parsed by `TelegramHtml` (m13,
decision 4). The new parsers live next to it in the plugin and give the same `(text, List<TextEntity>)`.

## Decisions
1. **MarkdownV2 as Telegram.** `*bold*`, `_italic_`, `__underline__`, `~strike~`, `||spoiler||`, `` `code` ``,
   ```` ```lang\npre``` ````, `[text](url)`, `>` quote lines, `**>` expandable quote ending with `||`. Entities nest
   as Telegram allows (not inside code/pre). Any of `_ * [ ] ( ) ~ ` > # + - = | { } . !` outside an entity marker must be
   escaped with `\`; inside code/pre only `` ` `` and `\`; inside a link url only `)` and `\`. `__` after `_` is
   underline (Telegram's ambiguity rule: `___italic underline_\r__`). Errors as Telegram: "can't parse entities:
   Character 'x' is reserved and must be escaped with the preceding '\'", "can't find end of Bold entity at byte offset
   N", and so on. A link that is not http(s) keeps only its text; `![x](tg://emoji?id=…)` keeps "x".
2. **Markdown (legacy) as Telegram.** `*bold*`, `_italic_`, `` `code` ``, ```` ```pre``` ```` (first line a language
   when followed by a newline), `[text](url)`. No nesting. `\` escapes only `_ * ` [`. An entity with no end: "can't find
   end of the entity starting at byte offset N".
3. **Tables first, then inline.** A table is a block of lines that all start and end with `|` (spaces around allowed):
   a header row, a separator row of `---`, `:---`, `---:` or `:---:` cells, then rows. It is cut out before the inline
   parse, so `|` and `-` need no escape there (in MarkdownV2 `\|` is a `|` inside a cell). Each cell is parsed with the
   same inline rules on its own. All rows must have the header's cell count (a short row is padded with empty cells,
   a long row breaks the table). A block that breaks a rule is no table: it goes to the inline parse as text (and in
   MarkdownV2 its reserved characters then need escapes, as in Telegram).
4. **Table entity.** `{type:"table", offset, length, table:{align:[…], rows:[[{text, entities}]]}}`. Row 0 is the header.
   `align` per column: "left", "center", "right" or null (start of the text's own direction). The message text holds the
   table as plain lines (`cell | cell`, rows by `\n`, no separator line), and the entity covers those lines; a Telegram
   client that skips `table` shows them. Cell entities: every kind but `table`, `pre`, `blockquote` and
   `expandable_blockquote`. Inside the text, no other entity may overlap or hold a table.
5. **HTML tables.** `<table>`, `<tr>`, `<th>`, `<td>` (optional `align` on the first row's cells). Whitespace between
   these tags is dropped; text outside a cell inside `<table>` is an error ("unexpected text in table").
6. **Core checks (REL-68).** Same as decision 3 of m13 plus: `table` needs `table.rows` with 1 to `Relay:MaxTableRows`
   rows of the same count, 1 to `Relay:MaxTableColumns`; each cell's entities follow REL-53 inside the cell's text;
   all entities, those of cells too, count in `Relay:MaxTextEntities`. Stored in the same jsonb as other entities.
7. **Client.** `format.ts` draws `table` as `<div class="table-scroll"><table>` with `<th>`/`<td>`, each cell drawn by
   the same `formatNodes` with `dir="auto"`; a cell with no letters (numbers, times, dates, signs) gets `dir="ltr"` so
   `12:30` and `-5` never flip; column `align` sets `text-align`, else the cell's start. The wrapper scrolls sideways
   on a narrow screen. Borders and header background from the design-system tokens; a test measures text contrast in
   both themes (WCAG AA, 4.5:1).

## Risks
- A bot that sent Markdown and relied on raw text now gets formatting or a 400 on bad markup. This is how Telegram
  works, so a bot made for Telegram is already correct.
