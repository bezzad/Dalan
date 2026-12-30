## ADDED Requirements

### Requirement: REL-74 A user deletes a message
`DELETE /api/bots/{bot id}/messages/{message id}` SHALL delete one message of this user's chat, from the user or the bot, also when the chat is stopped (REL-58) or the bot is suspended. It changes the message as REL-24, but a `reply_keyboard` with its options SHALL stay in the stub. The answer SHALL be the stub, also when it was deleted before. A message not in this chat SHALL get 404 `message_not_found`; no chat, 404 `chat_not_found`. The chat, its state and its numbers SHALL stay.

#### Scenario: Either side's message
- **GIVEN** user message 1 and bot message 2, pinned
- **WHEN** the user deletes 1 and then 2
- **THEN** both answers have `deleted` true, an empty text and a new `version`, nothing is pinned, and the bot gets 404 `message_not_found` when it edits 2

#### Scenario: Sent again
- **WHEN** the user deletes message 2 twice
- **THEN** both answers are 200 with the same `version`

#### Scenario: The chat goes on
- **GIVEN** the user deleted the last message, 5
- **WHEN** the bot writes
- **THEN** the message is accepted with id 6 and the bot is still in the user's list

#### Scenario: The keyboard stays
- **GIVEN** bot message 2 has the reply keyboard `[["Menu"]]`
- **WHEN** the user deletes message 2
- **THEN** its stub still has `reply_keyboard` `[["Menu"]]` and no text, file or inline buttons

#### Scenario: Not this user's
- **GIVEN** message 9 is only in the chat of user A
- **WHEN** user B, with a chat of 2 messages with the same bot, deletes message 9
- **THEN** B gets 404 `message_not_found` and A's message stays

#### Scenario: Locked bot
- **WHEN** the owner of a locked bot deletes or clears without this browser's passkey check
- **THEN** the response is 403 `passkey_required` and nothing changes

### Requirement: REL-75 A user clears a chat
`DELETE /api/bots/{bot id}/messages?up_to=N` SHALL remove every message of this user's chat with an `id` up to N (at most the last `id`), in one transaction, for the chats of REL-74. The highest one SHALL stay as the only stub, with `from` "bot", the next version and the chat's newest `reply_keyboard`; the other rows SHALL leave the database. The answer SHALL be that stub with `cleared` true.

#### Scenario: Clear
- **GIVEN** a chat with messages 1 to 5, and 2 is pinned
- **WHEN** the user clears with `up_to=5`
- **THEN** the database has one row of the chat, a stub with id 5, `pinned` is null, `oldest` is 5 and unread is 0

#### Scenario: The chat and the bot stay
- **WHEN** the user cleared the chat
- **THEN** the bot is still in the list, `started` is true, its commands stay, it can write, and the next message gets id 6

#### Scenario: A message that came later
- **GIVEN** the user saw messages up to 5 and the bot then sent message 6
- **WHEN** the user clears with `up_to=5`, twice
- **THEN** message 6 stays with its text, and the second call changes nothing

#### Scenario: The keyboard stays
- **GIVEN** bot message 2 has a reply keyboard and 3 to 5 have none
- **WHEN** the user clears with `up_to=5`
- **THEN** stub 5 has the keyboard of message 2

#### Scenario: Another chat
- **GIVEN** users A and B each have a chat with the same bot
- **WHEN** A clears
- **THEN** B's messages stay

#### Scenario: Nothing to remove
- **GIVEN** a cleared chat whose last id is 5
- **WHEN** the user clears with `up_to=5` or `up_to=99`
- **THEN** the answer is 200 with `id` 5 and `cleared` true, there is no event, and the next message, 6, shows

#### Scenario: Bad call
- **WHEN** the user clears with no `up_to`, with `up_to=x`, or a chat they do not have
- **THEN** the response is 400 `bad_request`, 400 `bad_request`, or 404 `chat_not_found`, and nothing changes

### Requirement: REL-76 A deleted message leaves the quotes
When a message is deleted or cleared, by the user or the bot, each kept message of the chat that replies to it SHALL lose the copy in the same transaction: its `reply_to` for the user has only `id`, `from`, an empty `text` and `deleted` true, with the next version and an event. For the bot, in updates and answers, such a message SHALL have no `reply_to`.

#### Scenario: Quote of a deleted message
- **GIVEN** bot message 4 replies to user message 3 "my secret"
- **WHEN** message 3 is deleted, by the user or by the bot
- **THEN** message 4 has a new `version` and `reply_to` with `id` 3, an empty `text` and `deleted` true, and no row of the chat holds "my secret"

#### Scenario: Quote after a clear
- **GIVEN** message 6 replies to message 5
- **WHEN** the user clears with `up_to=5`
- **THEN** message 6 stays and its `reply_to` has `deleted` true

#### Scenario: The bot edits the reply
- **GIVEN** bot message 4 replied to message 3, which was deleted
- **WHEN** the bot edits message 4
- **THEN** the answer has no `reply_to`

## MODIFIED Requirements

### Requirement: REL-16 History and sync
`GET /api/bots/{bot id}/messages` SHALL return `{"messages":[...],"pinned":...}` of this user's chat with that bot only, in rising `id` order (rising `version` with `after`). `pinned` is the chat's pinned message or null; `oldest` is the lowest `id` the server still holds for the chat, a deleted one too, or one above the last `id` when it holds none. `after` gives the messages with a higher `version`; `before` those with a lower `id`; `limit` sets the size, at most `Relay:MaxMessagesPerSync` (start 100).

#### Scenario: Fields of a message
- **WHEN** the history is read
- **THEN** each message has `id`, `version`, `from` ("user" or "bot"), `text`, `date` and, when set, `reply_keyboard`, `inline_keyboard`, `file`, `edited`, `pinned`, `deleted`, `not_delivered` and `received` (REL-63); a `reply_to` whose target was deleted has `deleted` true (REL-76)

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

#### Scenario: Oldest id
- **GIVEN** a chat whose messages 1 to 3 were swept and that has 4 and 5
- **WHEN** the user reads the history with `after`, with `before` or with neither
- **THEN** `oldest` is 4; when 4 and 5 are swept too, it is 6

### Requirement: REL-30 Files expire
A file SHALL expire `Relay:FileRetentionDays` (start 30) after it was saved. The file of a user message that ends "not delivered" SHALL expire at once, and so SHALL a file the user sent when the user deletes or clears its message (REL-74, REL-75), unless another message of that bot, not deleted, carries it. A sweep every `Relay:FileSweepMinutes` (start 60) SHALL delete expired files from the disk and the table.

#### Scenario: Old file
- **GIVEN** a file saved more than the retention time ago
- **WHEN** the sweep runs
- **THEN** the file is gone from disk and a download answers 404 `file_not_found`

#### Scenario: Bot never read it
- **GIVEN** a user's file message that expired before the bot read it
- **WHEN** the sweep runs
- **THEN** the file is gone from disk

#### Scenario: User deletes a file message
- **GIVEN** a file the user sent, which the bot already got
- **WHEN** the user deletes that message
- **THEN** the user and the bot get 404 `file_not_found` for it, and the next sweep removes it from disk

#### Scenario: The bot's own file stays
- **GIVEN** the bot sent one uploaded photo to users A and B
- **WHEN** user A deletes the message
- **THEN** A gets 404 `file_not_found`, B still sees the photo and the bot can send its `file_id` again

### Requirement: REL-52 Reply to a message
A message MAY reply to a message of its chat: the user sends `reply_to` (a message id) in the JSON of REL-15 or the header `X-Reply-To` with a file (REL-28); a bot sends `reply_to` in `POST /v1/messages`. A target that is missing or deleted SHALL get 404 `message_not_found`, and nothing is stored. The message SHALL keep a copy of the target as it is then (`reply_to`: `id`, `from`, `text`, `file`) in history, events, updates and answers, until the target is deleted (REL-76).

#### Scenario: User replies to the bot
- **GIVEN** bot message 2 says "Which session?"
- **WHEN** the user sends "the second" with `reply_to` 2
- **THEN** the bot's update has the message with `reply_to` `{"id":2,"from":"bot","text":"Which session?"}`, and the user's history has the same

#### Scenario: Bot replies to the user
- **GIVEN** user message 3
- **WHEN** the bot posts a message with `reply_to` 3
- **THEN** the user's history has the bot message with `reply_to.id` 3 and `reply_to.from` "user"

#### Scenario: The copy stays
- **GIVEN** bot message 4 replies to user message 3 "hello"
- **WHEN** the bot edits message 4
- **THEN** message 4 still has `reply_to.text` "hello"

#### Scenario: No such message
- **WHEN** the user or the bot replies to a message that does not exist, is deleted, or is of another chat
- **THEN** the response is 404 `message_not_found` and nothing is stored

#### Scenario: Target deleted during the send
- **GIVEN** a reply to message 3 is on its way
- **WHEN** message 3 is deleted before the reply is saved
- **THEN** the reply gets 404 `message_not_found`, and no copy of message 3 is stored
