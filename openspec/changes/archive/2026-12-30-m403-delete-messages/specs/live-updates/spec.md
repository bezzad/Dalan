## MODIFIED Requirements

### Requirement: LIVE-02 New messages arrive live
Every new or changed message of a chat (sent, edited, deleted, pinned or unpinned), from the bot or from the user, SHALL be sent to every open stream of that chat's user as an event named `message`, with JSON data `bot_id` and `message` (the same shape as in REL-16, with its new `version`). A clear (REL-75) SHALL be one such event, with the stub and `cleared` true.

#### Scenario: Bot answers
- **GIVEN** a user with an open stream who started a bot
- **WHEN** the bot sends "hello"
- **THEN** the stream gets a `message` event with that bot's id, `from` "bot" and `text` "hello"

#### Scenario: Same user on a second device
- **GIVEN** a user with an open stream
- **WHEN** the same user sends a message from another connection
- **THEN** the stream gets a `message` event with `from` "user"

#### Scenario: Bot edits
- **GIVEN** a user with an open stream and bot message 2
- **WHEN** the bot edits message 2
- **THEN** the stream gets a `message` event for message 2 with the new text and a higher `version`

#### Scenario: Clear on another device
- **GIVEN** a user with two open streams and a chat with 200 messages
- **WHEN** the user clears the chat on one device
- **THEN** each stream gets one `message` event with `cleared` true, and no stream is closed
