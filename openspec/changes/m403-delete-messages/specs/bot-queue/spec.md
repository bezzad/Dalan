## ADDED Requirements

### Requirement: Q-10 A deleted message leaves the queue
When the user deletes or clears messages (REL-74, REL-75), every update of that chat that waits for the bot and is about one of them, the message itself or a press on its button, SHALL leave the queue, handed out before or not. An update that only quotes one SHALL stay and lose the quote. A `chat_moved` update SHALL stay. A deleted "pending" message SHALL count as "not delivered". An update already given to the bot cannot be taken back.

#### Scenario: Deleted before the bot reads
- **GIVEN** the bot is offline and user message 1 waits
- **WHEN** the user deletes it and the bot then polls
- **THEN** the bot gets no update, and message 1 never becomes "received"

#### Scenario: Given but not confirmed
- **GIVEN** the bot got the update of message 1 and did not confirm it
- **WHEN** the user clears the chat and the bot polls again with the same offset
- **THEN** the update is not returned again

#### Scenario: Press on a deleted message
- **GIVEN** a press on a button of bot message 2 waits
- **WHEN** the user deletes message 2
- **THEN** the bot does not get the press

#### Scenario: Others stay
- **GIVEN** updates of users A and B wait, and a message of A with an id above `up_to`
- **WHEN** A clears with that `up_to`
- **THEN** the bot gets B's update and A's later message

## MODIFIED Requirements

### Requirement: Q-07 Queue survives a restart
On start the server SHALL put every "pending" or "received" user message that is not expired and not deleted back in its bot's queue, and SHALL mark every expired "pending" message "not delivered". An expired "received" message SHALL stay "received".

#### Scenario: Restart with a waiting message
- **GIVEN** a "pending" message younger than the expiry
- **WHEN** the server restarts
- **THEN** the bot's next get-updates call returns it with the same update id

#### Scenario: Restart with a received, not confirmed message
- **GIVEN** a "received" message younger than the expiry
- **WHEN** the server restarts
- **THEN** the bot's next get-updates call returns it again, and it stays "received"

#### Scenario: Restart with an expired message
- **GIVEN** a "pending" message older than the expiry
- **WHEN** the server restarts
- **THEN** the bot does not get it and it is marked "not delivered"

#### Scenario: Restart with a deleted message
- **GIVEN** a "received" message younger than the expiry that was deleted
- **WHEN** the server restarts
- **THEN** the bot does not get it
