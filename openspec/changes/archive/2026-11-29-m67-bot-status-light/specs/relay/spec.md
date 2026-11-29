## MODIFIED Requirements

### Requirement: REL-33 Bot status
The server SHALL remember when each bot last called get-updates, through any bot door. A bot is online while a get-updates call of it runs, and for `Relay:BotOnlineSeconds` (start 60) after its last call ended. An online bot is slow when no call runs and the last one ended more than `Relay:BotSlowSeconds` (start 10) ago, or when the gap between its last two calls was longer than that; a gap of `BotOnlineSeconds` or more is a return, not slow. `GET /api/bots/{bot id}/status` SHALL answer `{"online": bool, "slow": bool, "last_seen": time or null}`, and every other answer with `online` SHALL have `slow` too. The last-seen time SHALL survive a restart (it may be up to `BotOnlineSeconds` older there).

#### Scenario: Polling now
- **WHEN** a bot's get-updates call is waiting
- **THEN** the status is `online` true and `slow` false

#### Scenario: Slow
- **GIVEN** the slow setting at 10 and a bot whose last get-updates call ended 20 seconds ago
- **WHEN** a user asks, and again after the bot waited 20 seconds between two calls and polls now
- **THEN** both times the status is `online` true and `slow` true

#### Scenario: Back from offline
- **GIVEN** a bot that was offline for an hour
- **WHEN** it polls again
- **THEN** the status is `online` true and `slow` false

#### Scenario: Gone quiet
- **GIVEN** a bot's last get-updates call ended at 12:00
- **WHEN** a user asks at 12:02 with the setting at 60
- **THEN** the status is `online` false, `slow` false and `last_seen` 12:00

#### Scenario: Never polled
- **WHEN** a user asks for a bot that never called get-updates
- **THEN** the status is `online` false and `last_seen` null

#### Scenario: After a restart
- **GIVEN** a bot polled and the server restarted
- **WHEN** a user asks
- **THEN** `last_seen` is not null
