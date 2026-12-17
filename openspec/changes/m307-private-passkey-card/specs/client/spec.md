## MODIFIED Requirements

### Requirement: CLI-187 Login with Passkey on a bot's page
A private bot's page (CLI-154) SHALL have a "Login with Passkey" switch (REL-69) with the grey line "The chat opens only
after your passkey, not with a normal login." With no `passkey_site` it SHALL be disabled, with "First make a console
site with a passkey." and a small "Console guide" button. On or off SHALL go to the check on the console site (SITE-64)
and come back to the page; off asks first. After Private changes, the page SHALL take the whole bot from the server's
answer (`passkey` and `passkey_site` too).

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
- **THEN** the Passkey card shows at once with the switch enabled, with no reload
