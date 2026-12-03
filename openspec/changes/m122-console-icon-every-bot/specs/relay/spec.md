## MODIFIED Requirements

### Requirement: REL-67 The console address, only for the builder
The answer of `GET /api/bots/by-username/{username}` (REL-13) SHALL have `console_url` (the address of the linked site, REL-65) only when the caller is the bot's builder and the site is still the builder's. The bot MAY be public or private. In every other case the field SHALL be missing.

#### Scenario: The builder
- **GIVEN** the bot `mypcbot`, public or private, is linked to the builder's site `homepc`
- **WHEN** the builder looks it up
- **THEN** `console_url` is `https://homepc.<sites domain>`

#### Scenario: Public, or another user
- **WHEN** another user looks up a public linked bot
- **THEN** there is no `console_url`

#### Scenario: The site is gone
- **GIVEN** `mypcbot` linked to `homepc`
- **WHEN** the builder deletes `homepc` and looks the bot up
- **THEN** there is no `console_url`
