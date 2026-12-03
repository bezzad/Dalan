## MODIFIED Requirements

### Requirement: CLI-153 The console icon only for the owner
When the found bot has `console_url` (REL-67), or, with none, the bot is one of the signed-in builder's bots and the builder has a console site (a site with login mode passkey, CLI-164), the chat header SHALL show the Console app's own icon as a round button labelled "Console", before the bell and after search, on a phone and a computer; a press SHALL open that address in a new top-level page (`noopener`). `console_url` wins over the builder's console site. With neither there SHALL be no icon and no trace of the link.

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
