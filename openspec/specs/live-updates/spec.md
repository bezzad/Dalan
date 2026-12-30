# live-updates Specification

## Purpose
How a new message reaches an open client at once: the outbox, the notifier seam and the event stream.

## Requirements

### Requirement: LIVE-01 Event stream
`GET /api/events` SHALL answer a logged-in user with a Server-Sent Events stream (`Content-Type: text/event-stream`) that stays open. It is a Client API call (REL-12).

#### Scenario: Open the stream
- **WHEN** a logged-in user calls `GET /api/events`
- **THEN** the response is 200 with content type `text/event-stream` and stays open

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

### Requirement: LIVE-03 Only the chat's user gets the event
A message SHALL NOT be sent to a stream of any other user.

#### Scenario: Two users of one bot
- **GIVEN** users A and B both have an open stream and both started the same bot
- **WHEN** the bot sends a message to A
- **THEN** A's stream gets it and B's stream gets nothing

### Requirement: LIVE-04 Events go through the outbox
A `MessageChanged` event SHALL be written to the table `relay.outbox` in the same transaction as the change of its message. A worker SHALL read the table, pass each event to the notifier and remove it. An event that was not passed on (for example after a crash) SHALL be passed on later; the worker looks at least every `Relay:OutboxPollSeconds` (start 5).

#### Scenario: Message and event are saved together
- **GIVEN** the worker is not running
- **WHEN** a message is saved
- **THEN** one outbox row for that message exists

#### Scenario: Event is removed after it is passed on
- **WHEN** the worker has passed an event to the notifier
- **THEN** its outbox row is gone

#### Scenario: Left-over event
- **GIVEN** an outbox row that nobody announced, and its user has an open stream
- **WHEN** the poll time passes
- **THEN** the stream gets the event

### Requirement: LIVE-05 Heartbeat
An open stream SHALL get a comment line every `Relay:StreamHeartbeatSeconds` (start 20), so proxies keep it open and a dead connection is noticed.

#### Scenario: Quiet stream
- **GIVEN** an open stream with no new messages
- **WHEN** the heartbeat time passes
- **THEN** the stream gets a comment line

### Requirement: LIVE-06 Stream limit per user
A user SHALL have at most `Relay:MaxStreamsPerUser` open streams (start 5). When a new stream goes over the limit, the oldest stream of that user SHALL be closed.

#### Scenario: One stream too many
- **GIVEN** the limit is 2 and a user has 2 open streams
- **WHEN** the user opens a third
- **THEN** the first stream ends and the other two stay open

### Requirement: LIVE-07 Stream ends with the session and with the server
A stream SHALL end when its session expires and when the server starts to stop.

#### Scenario: Session expires
- **GIVEN** an open stream
- **WHEN** the session's lifetime passes
- **THEN** the stream ends

#### Scenario: Server stops
- **GIVEN** an open stream
- **WHEN** the server starts to stop
- **THEN** the stream ends without waiting

### Requirement: LIVE-08 A slow reader is cut off
Each stream SHALL buffer at most `Relay:StreamBufferSize` events (start 100). When the buffer is full the stream SHALL be closed, so the client reconnects and syncs, and other users are not slowed down.

#### Scenario: Reader does not keep up
- **GIVEN** a subscription with buffer size 2 that is not read
- **WHEN** 3 events are published for its user
- **THEN** the subscription is closed

### Requirement: LIVE-09 Answers to button presses
A bot's answer to a press (REL-22) SHALL be sent to every open stream of the user who pressed as an event named `answer`, with JSON data `bot_id`, `callback_id`, `text` (may be missing) and `show_alert`. It is not stored: a user with no open stream does not get it.

#### Scenario: Answer
- **GIVEN** the user pressed a button and has an open stream
- **WHEN** the bot answers with "Saved"
- **THEN** the stream gets an `answer` event with `text` "Saved" and the press id

### Requirement: LIVE-10 Read position on other devices
After a read (REL-32), every open stream of that user SHALL get an event named `read` with JSON data `bot_id` and `unread`. It is not stored: a lost one is fixed by the next list load.

#### Scenario: Read on the phone
- **GIVEN** a user with an open stream on a laptop
- **WHEN** the same user reads a chat on the phone and 1 bot message stays unread
- **THEN** the laptop's stream gets a `read` event with that bot's id and `unread` 1

### Requirement: LIVE-11 Chat action
A bot's chat action (REL-62) SHALL be sent to every open stream of that chat's user as an event named `action`, with JSON data `bot_id`, `action` and `seconds` (setting `Relay:ChatActionSeconds`, start 5: how long the client shows it). It is not stored: a user with no open stream does not get it.

#### Scenario: Typing reaches the user
- **GIVEN** a user with an open stream
- **WHEN** the bot sends action `typing` to that user
- **THEN** the stream gets an `action` event with that bot's id, `action` "typing" and `seconds` 5

#### Scenario: Only the chat's user
- **GIVEN** users A and B each have an open stream
- **WHEN** the bot sends an action to user A
- **THEN** only A's stream gets the event
