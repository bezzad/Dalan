## ADDED Requirements

### Requirement: REL-62 Chat action
A bot SHALL be able to tell a user of an active chat what it is doing: `POST /v1/chats/{user id}/action` with `{"action": A}` (and the same through the gateway for every door). `A` SHALL be one of `typing`, `upload_photo`, `upload_video`, `upload_voice`, `upload_document`, `record_voice`, `record_video`. The answer SHALL be `{"ok":true}`. The action SHALL NOT be stored and SHALL NOT change the chat's `version`; it reaches the user's open streams as an `action` event (LIVE-11). Another action is 400 `bad_action`. A chat that is not active is 403 `chat_not_active`, or `chat_moved` (REL-56). It counts in the bot's call limit (SEC-01) like every bot call.

#### Scenario: Typing
- **GIVEN** a user who started the bot
- **WHEN** the bot posts action `typing` for that user
- **THEN** the answer is `{"ok":true}` and the user's stream gets an `action` event with `action` "typing"

#### Scenario: Not stored
- **WHEN** the bot posts an action
- **THEN** the chat's history and `version` do not change

#### Scenario: Unknown action
- **WHEN** the bot posts action `dancing`
- **THEN** the response is 400 with error code `bad_action`

#### Scenario: User who never started the bot
- **WHEN** the bot posts an action for a user without an active chat
- **THEN** the response is 403 with error code `chat_not_active`

### Requirement: REL-63 Received mark
A user message whose delivery state is "received" or "delivered" (Q-03) SHALL have `received` true in its JSON (REL-16, LIVE-02), unless it is deleted. A bot message, and a "pending" or "not delivered" one, SHALL have no `received`.

#### Scenario: Waiting for the bot
- **WHEN** a user sends a message and the bot has not polled yet
- **THEN** the message has no `received` and no `not_delivered`

#### Scenario: Bot got it
- **GIVEN** a user message with `version` 1
- **WHEN** the bot's get-updates call returns it
- **THEN** the message has `received` true and `version` 2, and a sync with `after=1` returns it

#### Scenario: Confirmed
- **GIVEN** the bot got the message
- **WHEN** the bot confirms it with the next offset
- **THEN** the message still has `received` true and keeps its `version`

## MODIFIED Requirements

### Requirement: REL-16 History and sync
`GET /api/bots/{bot id}/messages` SHALL return `{"messages":[...],"pinned":...}` of this user's chat with that bot only, in rising `id` order (rising `version` with `after`). `pinned` is the chat's pinned message or null. `after` gives the messages with a higher `version`; `before` those with a lower `id`; `limit` sets the size, at most `Relay:MaxMessagesPerSync` (start 100).

#### Scenario: Fields of a message
- **WHEN** the history is read
- **THEN** each message has `id`, `version`, `from` ("user" or "bot"), `text`, `date` and, when set, `reply_keyboard`, `inline_keyboard`, `file`, `edited`, `pinned`, `deleted`, `not_delivered` and `received` (REL-63)

#### Scenario: Open a chat
- **GIVEN** a chat with messages 1 to 5
- **WHEN** the user calls it with `limit=3` and no other parameter
- **THEN** the newest messages 3, 4 and 5 are returned in that order

#### Scenario: Limit not given or too big
- **GIVEN** the maximum is 2 and the chat has 5 messages
- **WHEN** the user calls it with no `limit`, or with `limit=50`
- **THEN** 2 messages are returned

#### Scenario: Sync after a number
- **GIVEN** a chat with messages 1 to 5 and no change
- **WHEN** the user calls it with `after=2&limit=2`
- **THEN** the messages 3 and 4 are returned (the oldest after version 2)

#### Scenario: Sync brings a change
- **GIVEN** a chat with messages 1 to 3, and the bot then edits message 1
- **WHEN** the user calls it with `after=3`
- **THEN** only message 1 is returned, with its new text and `version` 4

#### Scenario: Older messages
- **GIVEN** a chat with messages 1 to 5
- **WHEN** the user calls it with `before=4&limit=2`
- **THEN** the messages 2 and 3 are returned (the newest before 4)

#### Scenario: Another user's chat
- **GIVEN** user A and user B each have a chat with the same bot
- **WHEN** user A reads the messages of that bot
- **THEN** no message of user B is returned

#### Scenario: Bad parameter
- **WHEN** the user calls it with `after=abc`
- **THEN** the response is 400 with error code `bad_request`

### Requirement: REL-31 "Not delivered" and "received" are shown
When a user message becomes "not delivered" (Q-02, Q-04, Q-07) or "received" (Q-03), it SHALL get the next `version` of its chat and a `MessageChanged` event, in the same transaction. The message then has `not_delivered` true, or `received` true (REL-63). A message that becomes "delivered" gets no new version.

#### Scenario: Expired while the bot is away
- **GIVEN** a user message with `version` 1 that the bot never read
- **WHEN** its expiry passes and the sweep runs
- **THEN** the message has `not_delivered` true and `version` 2, and a sync with `after=1` returns it

#### Scenario: Replaced by a newer command
- **WHEN** a user sends two messages before the bot reads
- **THEN** the first has `not_delivered` true and the second has no `not_delivered`

#### Scenario: Received is shown
- **GIVEN** a user message with `version` 1
- **WHEN** the bot's get-updates call returns it
- **THEN** the message has `received` true and `version` 2, and the user's stream gets a `message` event for it

#### Scenario: Delivered stays quiet
- **WHEN** the bot confirms a user message it received
- **THEN** the message keeps its `version` and has no `not_delivered`
