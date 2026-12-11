## MODIFIED Requirements

### Requirement: CON-73 Token history
The console SHALL have a Token history page, a page of ⚙︎ Settings (CON-170) that is also opened from the usage popover, that counts the tokens of every Claude transcript (subagents included) and Codex session on the PC by engine, model and local day, for the last 1, 7, 30 or 90 days, for all engines or one. Tokens SHALL be split into input, cache read, cache write and output. It SHALL show the total, sessions, each engine's share, a chart, a type bar and a table by model or day, store nothing and show no cost.

#### Scenario: Two engines
- **GIVEN** a Claude transcript with one answer written on two lines, and a Codex session with two `token_count` events where the second repeats the first
- **WHEN** the page asks for the last 7 days
- **THEN** the answer counts the Claude answer once and the Codex tokens once, each under its engine and model

#### Scenario: One engine
- **WHEN** the page asks for engine `codex`
- **THEN** only Codex models and Codex sessions are counted

## ADDED Requirements

### Requirement: CON-170 Token history inside Settings as the approved prototype
Token history SHALL be the Settings page `#settings/tokens`, with the Settings menu beside it on a computer, the page
heading (icon, "Token history" and one grey line) and, on a phone, Back to the Settings list. Its parts SHALL be, in
order: the range, engine and app chips with Refresh; three stat cards (tokens processed, output tokens, sessions); a
"Tokens per day" section with each engine's total and the chart; By app; Tokens by type; Breakdown by model or day;
Totals. Each part SHALL be a Settings section (a title over one bordered box). The old address `#tokens` SHALL open the page.

#### Scenario: Opened from Settings
- **WHEN** the owner presses the Token history row in Settings
- **THEN** the address is `#settings/tokens`, the Settings menu stays and the stat cards, chart and tables show

#### Scenario: Old address
- **WHEN** the console is opened at `#tokens`
- **THEN** it shows the Token history page of Settings

#### Scenario: Both languages
- **WHEN** the page is Persian
- **THEN** the sections mirror, and numbers are in page digits, left to right inside
