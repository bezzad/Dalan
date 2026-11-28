## ADDED Requirements

### Requirement: REL-58 Delete a chat from my list
`DELETE /api/bots/{bot id}/chat` SHALL stop this user's chat with the bot and answer `{"deleted":true}`: the bot leaves the user's list (REL-14), `started` (REL-13) is false, and the bot gets `chat_not_active` when it writes to the user. The messages SHALL stay for the admin until the normal expiry (REL-44). The next message of the user SHALL start the chat again. With no chat the answer SHALL be 404 `chat_not_found`.

#### Scenario: Delete a chat
- **GIVEN** a user who wrote to a bot
- **WHEN** the user calls `DELETE /api/bots/{bot id}/chat`
- **THEN** `GET /api/bots` no longer has the bot, `started` is false, and a message from the bot to the user gets 403 `chat_not_active`

#### Scenario: Write again
- **GIVEN** a deleted chat
- **WHEN** the user sends `/start` to the bot again
- **THEN** the bot gets the message and is in the user's list again

#### Scenario: No chat
- **WHEN** a user deletes the chat with a bot they never wrote to
- **THEN** the response is 404 `chat_not_found`

## MODIFIED Requirements

### Requirement: REL-13 Find a bot by username
`GET /api/bots/by-username/{username}` SHALL return the bot's `id`, `username`, `name` and `started` (whether this user has an active chat with it; a deleted chat (REL-58) is not). The username SHALL match without regard to letter case. An unknown username SHALL get HTTP 404 with error code `bot_not_found`.

#### Scenario: Known bot, not started
- **GIVEN** a bot named `ArcaneBot` that the user never wrote to
- **WHEN** the user calls `GET /api/bots/by-username/arcanebot`
- **THEN** the response is 200 with `username` "ArcaneBot" and `started` false

#### Scenario: Known bot, started
- **GIVEN** the user sent a message to the bot
- **WHEN** the user asks for the bot by username
- **THEN** `started` is true

#### Scenario: Unknown bot
- **WHEN** the user asks for a username that no bot has
- **THEN** the response is 404 `bot_not_found`

### Requirement: REL-14 List my bots
`GET /api/bots` SHALL return `{"bots":[...]}` with every bot this user has an active chat with, newest chat first, and no other bot; a deleted chat (REL-58) is not in it. Each bot has `id`, `username`, `name`, `unread` (REL-32), `online` and `last_seen` (REL-33).

#### Scenario: Two users, two bots
- **GIVEN** user A wrote to bot 1 and user B wrote to bot 2
- **WHEN** user A calls `GET /api/bots`
- **THEN** the list holds bot 1 only

#### Scenario: No chat yet
- **WHEN** a new user calls `GET /api/bots`
- **THEN** the list is empty

#### Scenario: Unread and status in the list
- **GIVEN** a user wrote to a bot that never polled, and the bot then sent two messages
- **WHEN** the user calls `GET /api/bots`
- **THEN** that bot has `unread` 2, `online` false and `last_seen` null
