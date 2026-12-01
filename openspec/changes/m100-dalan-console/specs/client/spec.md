## ADDED Requirements

### Requirement: The console icon only for the owner (CLI-153)
The chat header of a bot linked to a site (REL-65) SHALL show a console icon only to the bot's builder, and only when the bot is private (REL-64). A press SHALL open `https://<site>.<sites domain>/` in a new top-level page. Any other user SHALL see no icon and no trace of the link.

#### Scenario: Owner and stranger
- **GIVEN** the private `@mypcbot` is linked to `k3x9q2pc`
- **WHEN** its builder opens the chat, and later the bot is made public
- **THEN** the icon shows first and is gone after the change
