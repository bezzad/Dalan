## MODIFIED Requirements

### Requirement: CLI-202 The console in the showcase
The showcase SHALL have, after the customers' sites, games, bots and integrations, the part "From Dalan" («از خود دالان») with Dalan Console: a phone and a desktop picture (CLI-198), its name, one line and, under the picture, one button «اطلاعات بیشتر» / "More information" to `/guide/console`. The part SHALL have no demo. It SHALL NOT look like a customer's card: the button stays on the site. Under the page's title a button SHALL jump to the part.

#### Scenario: Its place
- **WHEN** a visitor opens the showcase in Persian or English
- **THEN** the part is the last one, under its own title, and its button opens `/guide/console` in the same tab

#### Scenario: Only the picture and the button
- **WHEN** the part is drawn at 320px, 390px or on a desktop, in both languages and themes
- **THEN** the button is its only control and stands right under the picture, with no empty room between them or after it

#### Scenario: Not lost under the customers' work
- **WHEN** the visitor presses the button under the page's title
- **THEN** the page scrolls to the part

#### Scenario: Still while it loads
- **WHEN** the list of the customers' work arrives late
- **THEN** nothing on the screen jumps: the list keeps its place from the start

## REMOVED Requirements

### Requirement: CLI-205 A preview of the console a visitor can operate
**Reason**: The preview did not look like the real console and visitors did not understand it (owner, 2026-12-25).
**Migration**: The part keeps its real pictures; its button opens the console guide (CLI-202).
