## ADDED Requirements

### Requirement: CLI-151 The bot is answering
On an `action` event (LIVE-11) for the open chat, the chat header SHALL show the action in words under the bot's name, with three moving dots (still with reduced motion), in the user's language: "typing", "sending a photo", "sending a video", "sending a voice message", "sending a file", "recording a voice message", "recording a video". It SHALL go after the event's `seconds`, or at once when a message of that bot arrives. A new action SHALL replace it and start the time again.

#### Scenario: Typing
- **GIVEN** the chat of `@mofidbot` is open in English
- **WHEN** an `action` event "typing" with `seconds` 5 arrives for that bot
- **THEN** the header shows "typing" with moving dots under the bot's name

#### Scenario: Gone after the time
- **GIVEN** the header shows "typing"
- **WHEN** 5 seconds pass with no new action
- **THEN** the line is gone

#### Scenario: Gone with the answer
- **GIVEN** the header shows "typing"
- **WHEN** the bot's message arrives
- **THEN** the line is gone at once

#### Scenario: Persian
- **WHEN** an `action` event "upload_document" arrives in Persian
- **THEN** the line reads "در حال ارسال فایل"

### Requirement: CLI-152 Ticks on the user's messages
The time line of a user message SHALL end with one tick when it has neither `received` nor `not_delivered` (saved on the server), and with two ticks when it has `received` (the bot got it, REL-63). A message with `not_delivered` SHALL show the "not delivered" mark (CLI-20) and no tick. A bot message SHALL have no tick. Each tick mark SHALL have a text for screen readers: "sent" or "received by the bot".

#### Scenario: Sent
- **WHEN** a user message with no `received` and no `not_delivered` is drawn
- **THEN** its time line ends with one tick, labelled "sent"

#### Scenario: Bot got it
- **GIVEN** a user message with one tick
- **WHEN** a `message` event brings it with `received` true
- **THEN** its time line ends with two ticks, labelled "received by the bot"

#### Scenario: Not delivered
- **WHEN** a user message with `not_delivered` true is drawn
- **THEN** its time line ends with the "not delivered" mark and has no tick
