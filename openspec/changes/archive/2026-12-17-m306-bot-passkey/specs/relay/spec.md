## ADDED Requirements

### Requirement: REL-69 Login with Passkey for a private bot
A bot SHALL have a "Login with Passkey" switch, off for every bot; adding it SHALL change no existing bot. Only the owner
SHALL turn it on, only on a private bot (else 409 `bot_not_private`), with `PUT /api/bots/{id}/passkey` and
`{"on": true, "code"}`: the one-time code of a passkey check (SITE-65), else 403 `passkey_required`. Turning it off SHALL
need a code or a recovery code (REL-71); an admin MAY turn it off with none. Each change SHALL be audited as `bot.passkey`.

#### Scenario: An existing bot keeps its old behaviour
- **GIVEN** a private bot made before this change
- **WHEN** its owner opens its chat with a normal session
- **THEN** `passkey` is false, and the chat, find and QR work as before

#### Scenario: On only with a passkey check
- **GIVEN** a private bot and its owner with a console site that has a passkey
- **WHEN** the owner sends `{"on": true}` with no code, then with the code of a check
- **THEN** the first is refused with 403 `passkey_required`; the second turns it on and gives the recovery codes once

### Requirement: REL-70 A locked bot opens only after a passkey check
While the switch is on, a session SHALL NOT open the bot. `POST /api/bots/{id}/passkey/unlock` with a code (SITE-65)
SHALL set the cookie `__Host-dalan_bot_passkey` for the user for `Relay:BotPasskeyHours`. Without it, find SHALL answer
only the name, icon and `"passkey_required": true`; calls under `/api/bots/{id}/` SHALL answer 403 `passkey_required`;
the live stream SHALL leave out the bot's events; a push SHALL have no text. The Bot API SHALL NOT change.

#### Scenario: A normal session is not enough
- **GIVEN** a bot with the switch on and its owner logged in by SMS
- **WHEN** the owner reads its messages, its QR, or finds it by username
- **THEN** the calls answer 403 `passkey_required`, and find answers only the bot's name and `passkey_required`

#### Scenario: The check opens it
- **GIVEN** the same owner
- **WHEN** the browser sends the code of a check to unlock
- **THEN** the chat, find and QR work; the same code a second time is refused

#### Scenario: The bot is not touched
- **GIVEN** a bot with the switch on
- **WHEN** the bot calls getUpdates and sendMessage with its token
- **THEN** both work as before

### Requirement: REL-71 Recovery codes of a bot's passkey
Turning the switch on SHALL answer `{"bot", "recovery_codes"}`: `Relay:BotRecoveryCodes` one-time codes like AUTH-37
(80 random bits, only their hashes kept), shown once. A recovery code SHALL turn the switch off once; then every code of
the bot is gone. A wrong code SHALL answer 403 `passkey_required`.

#### Scenario: A lost passkey
- **GIVEN** a bot with the switch on and its recovery codes
- **WHEN** the owner sends `{"on": false, "recovery_code"}` with one of them, then again with another
- **THEN** the first turns it off; the second is refused, since the codes are gone

### Requirement: REL-72 The check, and a public bot
`POST /api/bots/{id}/passkey/check` with `{"for": "chat" | "settings"}`, by the owner with a session, SHALL answer
`{"url"}` (SITE-64), or 409 `no_passkey_site`. The builder JSON (REL-45) SHALL have `passkey` and `passkey_site` (the
owner's site where the check runs, or null). Making the bot public while the switch is on SHALL need a code or recovery
code in the same body (else 403 `passkey_required`) and SHALL turn the switch off.

#### Scenario: Public turns it off
- **GIVEN** a bot with the switch on
- **WHEN** the owner makes it public without a code, then with a code
- **THEN** the first is refused; the second makes it public with the switch off, audited
