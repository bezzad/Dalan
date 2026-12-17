## MODIFIED Requirements

### Requirement: CLI-187 Login with Passkey on a bot's page
Every bot's page SHALL have a "Login with Passkey" switch (REL-69) with the grey line "The chat opens only after your
passkey, not with a normal login." It SHALL be disabled on a public bot (CLI-154), with "First make the bot private.",
and with no `passkey_site`, with "First make a console site with a passkey." and a small "Console guide" button. On or
off SHALL go to the check on the console site (SITE-64) and come back; off asks first.
The bot page SHALL remove the return code from the address immediately and use it once for the pending action on
that bot. A redirect from the old bot page (CLI-81) SHALL preserve its query and the passkey code until the page
reads it. The switch SHALL reflect the saved state, including after a reload.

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

#### Scenario: Reload after enabling
- **WHEN** the owner reloads after a successful return and save
- **THEN** the switch remains on, with no second save and no recovery codes on the reloaded page

#### Scenario: Cancelled or failed activation
- **GIVEN** the switch is off
- **WHEN** the owner cancels the check or the server rejects the code
- **THEN** the switch stays off on return and reload, and no recovery codes appear

#### Scenario: A check started with the old bot address
- **GIVEN** the owner started activation on a private bot
- **WHEN** the console returns to `/bots/<username>` with a valid code in the fragment
- **THEN** the dashboard keeps the query, removes the code from the address and uses it for one save
- **AND** the switch is on after the save and after a reload
