## MODIFIED Requirements

### Requirement: REL-33 Bot status
The server SHALL remember when each bot last called get-updates, through any bot door. A bot is online while a get-updates call of it runs, and for `Relay:BotOnlineSeconds` (start 60) after its last call ended. `GET /api/bots/{bot id}/status` SHALL answer `{"online": bool, "slow": bool (REL-61), "last_seen": time or null}`. The last-seen time SHALL survive a restart (it may be up to `BotOnlineSeconds` older there).

#### Scenario: Polling now
- **WHEN** a bot's get-updates call is waiting
- **THEN** the status is `online` true

#### Scenario: Gone quiet
- **GIVEN** a bot's last get-updates call ended at 12:00
- **WHEN** a user asks at 12:02 with the setting at 60
- **THEN** the status is `online` false and `last_seen` 12:00

#### Scenario: Never polled
- **WHEN** a user asks for a bot that never called get-updates
- **THEN** the status is `online` false and `last_seen` null

#### Scenario: After a restart
- **GIVEN** a bot polled and the server restarted
- **WHEN** a user asks
- **THEN** `last_seen` is not null

## ADDED Requirements

### Requirement: REL-61 Slow bot
An online bot (REL-33) SHALL be slow when no get-updates call of it runs and the last one ended more than `Relay:BotSlowSeconds` (start 10) ago, or when the gap between its last two calls was longer than that. A gap of `BotOnlineSeconds` or more is a return from offline, not slow. An offline bot is never slow. Every answer with `online` (the status, REL-14, the builder's bots) SHALL have `slow` beside it.

#### Scenario: Polling on time
- **WHEN** a bot polls again 3 seconds after its last call and that call is waiting
- **THEN** the status is `online` true and `slow` false

#### Scenario: Slow
- **GIVEN** the slow setting at 10 and a bot whose last get-updates call ended 20 seconds ago
- **WHEN** a user asks, and again after the bot polls (a 20 second gap) and waits
- **THEN** both times the status is `online` true and `slow` true

#### Scenario: Back from offline
- **GIVEN** a bot that was offline for five minutes
- **WHEN** it polls again
- **THEN** the status is `online` true and `slow` false
