## ADDED Requirements

### Requirement: The console stops when its bot is public or unlinked (REL-66)
When a bot linked to a site (REL-65) is made public (REL-64) or unlinked, the server SHALL send `console_off` with the bot's id on that site's tunnel at once (CON-13).

#### Scenario: Made public
- **GIVEN** a private bot linked to `homepc`, whose agent is online
- **WHEN** the builder makes the bot public
- **THEN** the agent of `homepc` gets `console_off` with the bot's id
