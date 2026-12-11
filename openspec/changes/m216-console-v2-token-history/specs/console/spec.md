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
