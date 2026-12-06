## ADDED Requirements

### Requirement: CON-72 Token history
The console SHALL have a Token history page, opened from a card in ⚙︎ Settings and from the usage popover. It SHALL count the tokens of every Claude transcript on the PC (subagents included, each answer once even when written on many lines) and of every Codex session (each `token_count` once, by how much its total grew), by engine, by model and by day of the PC's time zone, for the last 1, 7, 30 or 90 days, for all engines or one. Tokens SHALL be split into input (not cached), cache read, cache write and output; processed tokens are their sum. The page SHALL show the processed total and the number of sessions, each engine's share, a chart of processed tokens per hour (1 day) or per day, the totals by kind, a tokens-by-type bar, and a table by model or by day. It SHALL store nothing new and show no cost. A file SHALL be read once and then only what was added to it.

#### Scenario: Two engines
- **GIVEN** a Claude transcript with one answer written on two lines, and a Codex session with two `token_count` events where the second repeats the first
- **WHEN** the page asks for the last 7 days
- **THEN** the answer counts the Claude answer once and the Codex tokens once, each under its engine and model

#### Scenario: One engine
- **WHEN** the page asks for engine `codex`
- **THEN** only Codex models and Codex sessions are counted

#### Scenario: Old work
- **GIVEN** an answer 40 days old
- **WHEN** the page asks for the last 30 days
- **THEN** it is not counted; for 90 days it is

#### Scenario: A wrong range
- **WHEN** the page asks for 5 days or an unknown engine
- **THEN** it gets 400

#### Scenario: From Settings
- **WHEN** the owner opens ⚙︎ Settings and presses Token history
- **THEN** the page shows the total, the chart and the table by model, in both languages and both themes
