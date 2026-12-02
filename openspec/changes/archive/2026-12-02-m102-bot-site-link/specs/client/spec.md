## ADDED Requirements

### Requirement: CLI-155 The linked app of a bot
A bot's page (CLI-49) SHALL have a "Linked app" choice (REL-65): "None" and each of the builder's sites by name, with the bot's link chosen; a change SHALL be saved at once with a toast. With no site, it SHALL say so and link to "My apps".

#### Scenario: Choose
- **GIVEN** the builder owns the sites `homepc` and `shop`
- **WHEN** they choose `homepc` for a bot
- **THEN** the link is saved and a toast says so

#### Scenario: No site
- **WHEN** a builder with no site opens a bot's page
- **THEN** the choice says there is no app yet and links to My apps
