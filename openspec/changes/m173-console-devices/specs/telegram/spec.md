## MODIFIED Requirements

### Requirement: TG-27 sendPasskeyLink
The Dalan-only method `sendPasskeyLink` (optional `site`) SHALL make a one-time passkey link (SITE-31) for the bot's owner and send it as a message of the bot into the owner's own chat with that bot, only for an owner with no passkey and no lock (SITE-60). The answer SHALL be `true` and never hold the link. When the owner has not started the bot, it SHALL fail like a send to a user who did not start it (403); with no site, 400 `no site`; for an owner with a passkey or a lock, 403 `passkey proof required` and no message.

#### Scenario: The owner asks their bot
- **GIVEN** the owner of `vault` started their own bot and has no passkey yet
- **WHEN** the bot calls `sendPasskeyLink`
- **THEN** the answer is `true` with no link, and the owner's chat with the bot has a message with the link of `vault`

#### Scenario: The owner already has a passkey
- **GIVEN** the owner has a passkey
- **WHEN** the bot calls `sendPasskeyLink`
- **THEN** the answer is 403 and no message is sent
