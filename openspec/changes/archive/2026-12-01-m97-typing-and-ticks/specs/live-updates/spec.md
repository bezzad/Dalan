## ADDED Requirements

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
