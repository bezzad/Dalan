## ADDED Requirements

### Requirement: REL-64 A bot is public or private
A bot SHALL be public (start) or private, set by its builder or an admin with `PUT /api/builder/bots/{id}/visibility` and `{"private": true|false}` (else 400 `bad_request`), audited as `bot.visibility`; the bot's builder JSON (REL-45) has `private`. A private bot SHALL be found, written to and have its QR code only by its builder; others get 404 `bot_not_found`. Made private, it SHALL stop the other users' chats (as REL-58) and leave the showcase; asking for the showcase gets 409 `bot_private`.

#### Scenario: A stranger and a private bot
- **GIVEN** `mypcbot` is private
- **WHEN** another user looks for `mypcbot` or writes to it
- **THEN** both get 404 `bot_not_found`

#### Scenario: The builder
- **GIVEN** `mypcbot` is private
- **WHEN** its builder looks for it and writes to it
- **THEN** both work, and the builder's JSON of the bot has `private` true

#### Scenario: Made private
- **GIVEN** a user and the builder chat with a public bot that is in the showcase
- **WHEN** the builder makes it private
- **THEN** the user's chat stops (the bot gets `chat_not_active` writing to them), the builder's chat stays, and the bot leaves the showcase

#### Scenario: Manifest stays public
- **GIVEN** `mypcbot` is private
- **WHEN** anyone asks for `/@mypcbot/manifest.webmanifest` (REL-54)
- **THEN** it is served, so the builder can install the bot

#### Scenario: Showcase
- **WHEN** the builder of a private bot asks for the showcase
- **THEN** the answer is 409 `bot_private`
