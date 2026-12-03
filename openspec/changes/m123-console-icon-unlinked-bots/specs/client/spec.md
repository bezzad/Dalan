## MODIFIED Requirements

### Requirement: CLI-153 The console icon only for the owner
The chat header SHALL show the Console app's own icon (a round button labelled "Console", after search and before the bell) for the builder's own bot: the `console_url` of REL-67, else the builder's console site (login mode passkey, CLI-164). A press SHALL open it in a new page (`noopener`). Otherwise there SHALL be no icon.

#### Scenario: Owner
- **GIVEN** the found bot has `console_url` `https://homepc.dalans.ir`
- **WHEN** the chat opens
- **THEN** the header has the Console icon, which opens that address

#### Scenario: Owner's bot with no link
- **GIVEN** the found bot has no `console_url`, is the builder's own, and the builder has a console site
- **WHEN** the chat opens
- **THEN** the header has the Console icon, which opens the console site

#### Scenario: Anyone else
- **WHEN** the found bot has no `console_url` and is not the builder's bot, or the builder has no console site
- **THEN** the header has no console icon
