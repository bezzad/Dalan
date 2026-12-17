## ADDED Requirements

### Requirement: CLI-187 Login with Passkey on a bot's page
A private bot's page (CLI-154) SHALL have a "Login with Passkey" switch (REL-69) with the grey line "The chat opens only
after your passkey, not with a normal login." With no `passkey_site` it SHALL be disabled, with "First make a console
site with a passkey." and a small "Console guide" button. On or off SHALL go to the check on the console site (SITE-64)
and come back to the page; off asks first.

#### Scenario: No console site
- **GIVEN** a private bot whose owner has no site in mode passkey
- **WHEN** the owner opens the bot's page
- **THEN** the switch is disabled with "First make a console site with a passkey." and a Console guide button

#### Scenario: Turning it on
- **GIVEN** a private bot and a console site with a passkey
- **WHEN** the owner turns the switch on and confirms on the console site
- **THEN** the page comes back with the switch on and the recovery codes once

### Requirement: CLI-188 A locked chat
When find answers `passkey_required` (REL-70), the chat SHALL show the bot's icon and name in the header and one card in
place of the messages: "This bot opens with your passkey." and a primary "Confirm with passkey" button that goes to the
check (SITE-64) and comes back to the chat, which then loads. A code in the address (`#passkey=`) SHALL be removed at
once and sent to unlock.

#### Scenario: Open a locked chat
- **GIVEN** a bot with the switch on and a browser with no check
- **WHEN** the owner opens `/@<bot>` and presses "Confirm with passkey", then confirms on the console site
- **THEN** the chat opens with its messages, and the address has no code

### Requirement: CLI-189 Recovery codes and a public bot
After turning the switch on, the recovery codes (REL-71) SHALL show once in two columns with Copy, Download and Done
(as CLI-92). "Lost your passkey?" SHALL open a field for a recovery code that turns the switch off. Turning "Private" off
while the switch is on SHALL ask first, saying the passkey goes off too, then do the check.

#### Scenario: Recovery code
- **GIVEN** a bot with the switch on
- **WHEN** the owner presses "Lost your passkey?" and sends a recovery code
- **THEN** the switch is off, with a toast
