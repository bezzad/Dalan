## MODIFIED Requirements

### Requirement: Q-03 Delivered only after confirm
An update handed to the bot SHALL stay in the queue until the bot confirms it by calling get-updates with an offset greater than its id. Only then SHALL the message be marked "delivered". An offset SHALL confirm only updates that were already handed to the bot. Delivery is at least once. When an update is handed to the bot for the first time, its "pending" message SHALL be marked "received" (REL-63). A "received" message SHALL NOT become "not delivered": when it expires before a confirm, it leaves the queue and stays "received".

#### Scenario: No confirm
- **GIVEN** the bot got update 5
- **WHEN** it calls get-updates again with offset 5 or lower before the expiry
- **THEN** update 5 is returned again

#### Scenario: Handed out
- **GIVEN** update 5 is "pending"
- **WHEN** a get-updates call returns it
- **THEN** its message is marked "received"

#### Scenario: Confirm
- **GIVEN** the bot got update 5
- **WHEN** it calls get-updates with offset 6
- **THEN** update 5 is not returned again and its message is marked "delivered"

#### Scenario: Late confirm
- **GIVEN** the bot got update 5 before its expiry
- **WHEN** it calls get-updates with offset 6 after the expiry
- **THEN** the message is marked "delivered"

#### Scenario: Offset passes an update the bot never got
- **GIVEN** update 5 is in the queue and was never handed to the bot
- **WHEN** the bot calls get-updates with offset 9
- **THEN** update 5 is returned

#### Scenario: Handed out, not confirmed, expired
- **GIVEN** the bot got update 5 and did not confirm it
- **WHEN** it calls get-updates with offset 5 after the expiry
- **THEN** update 5 is not returned and its message stays "received"

### Requirement: Q-07 Queue survives a restart
On start the server SHALL put every "pending" or "received" user message that is not expired back in its bot's queue, and SHALL mark every expired "pending" message "not delivered". An expired "received" message SHALL stay "received".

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
