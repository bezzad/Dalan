## ADDED Requirements

### Requirement: CLI-180 The console guide for every system, linked from the guides
`/guide` SHALL show a line with a button to the console guide under the bot and site cards, and the Documentation menu
of My bots, My apps and Access keys SHALL have the console guide. The console guide's install step SHALL have the
system picker (CLI-135) with Linux, Raspberry Pi, macOS and Windows, first the browser's own system when it is one of
them. Linux and the Raspberry Pi show the install line; a system where the console does not run yet shows "Soon" and
no command.

#### Scenario: From the guide page
- **WHEN** a visitor opens `/guide`
- **THEN** a button opens `/guide/console`

#### Scenario: Windows
- **GIVEN** the console guide on a Windows browser
- **THEN** the picker has Windows chosen, with "Soon" and no install line
- **WHEN** they pick Linux
- **THEN** the install line shows
