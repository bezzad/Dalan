## MODIFIED Requirements

### Requirement: CLI-187 Login with Passkey on a bot's page
Every bot's page SHALL have a "Login with Passkey" switch (REL-69) with the grey line "The chat opens only after your
passkey, not with a normal login." It SHALL be disabled on a public bot (CLI-154), with "First make the bot private.",
and with no `passkey_site`, with "First make a console site with a passkey." and a small "Console guide" button. On or
off SHALL go to the check on the console site (SITE-64) and come back; off asks first.

#### Scenario: No console site
- **GIVEN** a private bot whose owner has no site in mode passkey
- **WHEN** the owner opens the bot's page
- **THEN** the switch is disabled with "First make a console site with a passkey." and a Console guide button

#### Scenario: Turning it on
- **GIVEN** a private bot and a console site with a passkey
- **WHEN** the owner turns the switch on and confirms on the console site
- **THEN** the page comes back with the switch on and the recovery codes once

#### Scenario: Made private on the page
- **GIVEN** a public bot and a console site with a passkey
- **WHEN** the owner turns Private on, on the bot's page
- **THEN** the page takes the whole bot from the answer (`passkey_site` too), and the Passkey card shows at once with
  the switch enabled, with no reload

#### Scenario: A public bot
- **GIVEN** a public bot
- **WHEN** the owner opens the bot's page
- **THEN** the Passkey card shows the switch off and disabled, with "First make the bot private."
