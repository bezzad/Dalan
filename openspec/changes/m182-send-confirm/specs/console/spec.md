## ADDED Requirements

### Requirement: CON-113 A sent message stays in the box until the console has it
Each message sent from the page SHALL carry an id. The console SHALL answer every id with an `ack` event that says
whether the message was taken, and SHALL take one id only once: a resent id is answered again and not sent to the
AI again. The page SHALL keep the text and photos in the box, and show the send button waiting, until the ack; it
SHALL clear them only on a taken ack. With no ack in `send_wait` seconds the page SHALL open a fresh stream and send
the same message once more; with still no ack it SHALL keep the text and say it was not sent. A refused message SHALL
stay in the box. Text not yet taken SHALL be kept in the browser and put back in the box when that session opens
again, unless its history already has it.

#### Scenario: The stream is half dead
- **GIVEN** a stream that looks open but drops what the page sends
- **WHEN** the owner sends "hello"
- **THEN** "hello" stays in the box and the send button waits; after `send_wait` seconds the page reconnects and sends
  it again; when it is taken the box is cleared

#### Scenario: The same message twice
- **WHEN** the console gets the message id `m1` twice
- **THEN** the AI gets it once, and both get an ack that it was taken

#### Scenario: Refused
- **WHEN** the owner sends a message with a photo that has expired
- **THEN** the ack says it was not taken, an error says why, and the text stays in the box

#### Scenario: The page closed before the ack
- **GIVEN** a message sent with no ack yet
- **WHEN** the owner reloads the page and opens the session
- **THEN** the text is back in the box, unless the chat already shows it

### Requirement: CON-114 Messages show when they were sent
The console SHALL give the time (`at`, Unix seconds) of each user message, answer and end of a turn, live and in the
history from the transcript. The page SHALL show a muted centered line with the day and hour above the first message
with a time and above any message `time_gap` minutes or more after the one before it: the hour alone today, the
weekday within a week, else the date. Each message with a time SHALL have its full date and time in a tooltip, and
the ✓ line of a finished turn SHALL end with its hour. Digits and calendar SHALL follow the page language.

#### Scenario: History
- **GIVEN** a session whose first message was sent on Thursday at 01:30, an answer at 01:31 and a message at 09:00
- **WHEN** the English page opens it on a later week day
- **THEN** a line "Thursday 01:30" is above the first message, none above the answer, and one above the 09:00 message

#### Scenario: Persian
- **WHEN** the Persian page shows a message of today at 14:05
- **THEN** its line says "۱۴:۰۵"

## MODIFIED Requirements

### Requirement: CON-61 A send waits for a dropped stream
When the session's event stream is down but the session is not ended, a sent message SHALL be kept, the stream SHALL reconnect at once, and the message SHALL be sent when it is back. The box SHALL keep the message until the console takes it (CON-113).

#### Scenario: Send while reconnecting
- **WHEN** the stream dropped and the owner sends a message
- **THEN** the page says it is reconnecting, and the message reaches the session after the stream is back
