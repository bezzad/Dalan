## MODIFIED Requirements

### Requirement: REL-53 Text formatting
`POST /v1/messages` and REL-23 SHALL accept `entities` (Telegram's `{type, offset, length, url, language}`, in UTF-16 units) of types `bold`, `italic`, `underline`, `strikethrough`, `spoiler`, `code`, `pre`, `text_link`, `blockquote`, `expandable_blockquote` and `table` (REL-68). Each SHALL lie inside the text; two SHALL be apart or nested; a `text_link` needs an http(s) `url`; at most `Relay:MaxTextEntities` (start 100). Else 400 `bad_entities`, nothing stored. They SHALL be kept and given out with the message.

#### Scenario: Bold word
- **WHEN** the bot posts "hi Ali" with `entities` `[{"type":"bold","offset":3,"length":3}]`
- **THEN** the user's history has the message with that entity

#### Scenario: Broken entities
- **WHEN** an entity goes past the end of the text, has an unknown type, a `text_link` has no http(s) `url`, or two entities cross
- **THEN** the response is 400 `bad_entities` and nothing is stored

## ADDED Requirements

### Requirement: REL-68 Table entity
A `table` entity SHALL carry `table`: `rows` (row 0 is the header), each a list of cells `{text, entities}`, and `align`, one of "left", "center", "right" or null per column. Its range in the message text SHALL hold the table as plain lines, so a client that does not know `table` still shows it. Rows SHALL have the same cell count, 1 to `Relay:MaxTableColumns` (start 20), and there SHALL be 1 to `Relay:MaxTableRows` (start 100) rows. Cell entities SHALL follow REL-53 inside the cell's text and SHALL NOT be `table`, `pre`, `blockquote` or `expandable_blockquote`. Every entity, those of cells too, SHALL count in `Relay:MaxTextEntities`. No other entity SHALL hold or cross a table. Else 400 `bad_entities`.

#### Scenario: A table is kept
- **WHEN** the bot posts "a | b\n1 | 2" with one `table` entity over it of 2 rows of 2 cells
- **THEN** the user's history has the message with that entity, its cells and alignment

#### Scenario: Rows of different length
- **WHEN** the bot posts a `table` whose second row has 3 cells and the first 2
- **THEN** the response is 400 `bad_entities` and nothing is stored

#### Scenario: Too many columns
- **GIVEN** `Relay:MaxTableColumns` is 2
- **WHEN** the bot posts a table of 3 columns
- **THEN** the response is 400 `bad_entities`
