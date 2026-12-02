## ADDED Requirements

### Requirement: CLI-153 The console icon only for the owner
When the found bot has `console_url` (REL-67), the chat header SHALL show a console icon (a terminal) before search, labelled "Console"; a press SHALL open that address in a new top-level page (`noopener`). With no `console_url` there SHALL be no icon and no trace of the link.

#### Scenario: Owner
- **GIVEN** the found bot has `console_url` `https://homepc.dalans.ir`
- **WHEN** the chat opens
- **THEN** the header has the console icon, which opens that address

#### Scenario: Anyone else
- **WHEN** the found bot has no `console_url`
- **THEN** the header has no console icon
