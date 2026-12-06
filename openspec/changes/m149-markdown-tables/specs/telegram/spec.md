## MODIFIED Requirements

### Requirement: TG-07 sendMessage
`sendMessage` with `chat_id` (the user's id) and `text` SHALL save the bot's message (REL-08) and return a Telegram `Message`: `message_id`, `from` (the bot), `chat` (`id`, `type` "private"), `date`, `text` and its `entities` (TG-25). A failure SHALL get the Telegram error of its kind: 400 for a bad text or chat, 403 for a user who has not started the bot or has stopped it. Parameters the adapter does not know SHALL be ignored.

#### Scenario: Answer a user
- **GIVEN** a user who started the bot
- **WHEN** the bot calls `sendMessage` with that user's id and "hello"
- **THEN** the result equals the saved example `sentMessage.json` and the user's history has the message

#### Scenario: User never started the bot
- **WHEN** the bot calls `sendMessage` for a user with no chat with it
- **THEN** the response is 403, the `description` starts with "Forbidden", and nothing is stored

#### Scenario: Empty or too long text
- **WHEN** the bot calls `sendMessage` with no text, or with a text over the limit
- **THEN** the response is 400 with "Bad Request: message text is empty", or "Bad Request: message is too long"

#### Scenario: Chat that cannot be
- **WHEN** the bot calls `sendMessage` with no `chat_id` or with `chat_id` "@channel"
- **THEN** the response is 400 "Bad Request: chat not found"

#### Scenario: Extra parameters
- **WHEN** the bot calls `sendMessage` with `disable_notification` true and `message_effect_id` "1"
- **THEN** the response is 200 and the stored text is the text as sent

### Requirement: TG-25 Formatting
`parse_mode` "HTML" SHALL turn Telegram's tags and character references into text and entities (REL-53); tag list in design.md, decision 4 of m13, plus `table`, `tr`, `th`, `td` (m149). "MarkdownV2" SHALL be parsed exactly as Telegram does: bold, italic, underline, strikethrough, spoiler, inline code, pre with a language, text links, blockquote and expandable blockquote, with Telegram's `\` escape rules. "Markdown" SHALL follow Telegram's legacy rules (`*bold*`, `_italic_`, `` `code` ``, ```` ```pre``` ````, `[text](url)`). All three SHALL give the same text and entities model. A link that is not http(s) SHALL keep only its text. Bad markup (an unknown or broken tag, an unescaped reserved character, an entity with no end) SHALL get 400 "Bad Request: can't parse entities: …" and nothing stored. As a Dalan extension, a GitHub-style table (header row, `|---|` separator with optional `:` for alignment, rows) in "MarkdownV2" or "Markdown", or an HTML `<table>`, SHALL become a `table` entity (REL-68) over the table's plain lines in the text; a block that is not a valid table SHALL be read as text. Without a parse mode, `entities` or `caption_entities` SHALL be taken as given, kinds Dalan does not draw left out. A returned `Message` SHALL carry `entities` or `caption_entities`.

#### Scenario: Bold and link
- **WHEN** the bot calls `sendMessage` with text `<b>Buy</b> &amp; <a href="https://dalanet.ir">see</a>` and `parse_mode` "HTML"
- **THEN** the stored text is "Buy & see" with a `bold` entity at 0 length 3 and a `text_link` at 6 length 3, and the result has the same `entities`

#### Scenario: Unknown tag
- **WHEN** the bot sends `a<br>b` with `parse_mode` "HTML"
- **THEN** the response is 400, the `description` starts with "Bad Request: can't parse entities", and nothing is stored

#### Scenario: Entities as given
- **WHEN** the bot calls `sendPhoto` with caption "cat" and `caption_entities` `[{"type":"italic","offset":0,"length":3}]`
- **THEN** the result has `caption_entities` with that entity

#### Scenario: MarkdownV2 bold and link
- **WHEN** the bot sends `*Buy* & [see](https://dalanet.ir)` with `parse_mode` "MarkdownV2"
- **THEN** the stored text is "Buy & see" with a `bold` entity at 0 length 3 and a `text_link` at 6 length 3, the same as the HTML scenario

#### Scenario: MarkdownV2 escaping
- **WHEN** the bot sends `Price: 5\.00 \*net\*` with `parse_mode` "MarkdownV2", and then `Price: 5.00`
- **THEN** the first is stored as "Price: 5.00 *net*" with no entities; the second gets 400 "Bad Request: can't parse entities: Character '.' is reserved and must be escaped with the preceding '\'"

#### Scenario: Legacy Markdown
- **WHEN** the bot sends ``*Hi* _there_ `x` `` with `parse_mode` "Markdown"
- **THEN** the stored text is "Hi there x" with `bold`, `italic` and `code` entities

#### Scenario: A table with a Persian column
- **WHEN** the bot sends, with `parse_mode` "MarkdownV2", the lines `| نام | ساعت | مبلغ |`, `|---|:---:|---:|`, `| علی | 12:30 | 1500 |`
- **THEN** the stored text is "نام | ساعت | مبلغ\nعلی | 12:30 | 1500" with one `table` entity over all of it: 2 rows of 3 cells, `align` [null, "center", "right"], cell (1,1) "12:30"

#### Scenario: HTML table
- **WHEN** the bot sends `<table><tr><th>a</th><th>b</th></tr><tr><td><b>1</b></td><td>2</td></tr></table>` with `parse_mode` "HTML"
- **THEN** it gets a `table` entity of 2 rows; cell (1,0) is "1" with a `bold` entity at 0 length 1

#### Scenario: A broken table stays text
- **WHEN** the bot sends with `parse_mode` "Markdown" the lines `| a | b |`, `| 1 | 2 |` (no separator row)
- **THEN** the message is stored as that text with no `table` entity
