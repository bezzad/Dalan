## ADDED Requirements

### Requirement: CLI-181 My consoles
The user menu SHALL have "My consoles" (glyph `terminal`) after "My apps" only when the user has a console site (a site in mode `passkey`, CLI-164). It opens `/consoles`: each console with its light and "online" or "offline", its name and address, the buttons "Open console" and "Add a device" (the device page of SITE-61, in a new tab), and, when the site is not locked (SITE-62), a note with the command `dalan console setup`. With no console, `/consoles` shows the console guide's start.

#### Scenario: A phone owner on a desktop
- **GIVEN** the user has the console `terminal` and logs in to Dalan on a desktop
- **WHEN** the user opens the user menu
- **THEN** it has "My consoles"; `/consoles` shows `terminal` with "Open console" and "Add a device"

#### Scenario: No console
- **WHEN** a user with no site in mode `passkey` opens the user menu
- **THEN** it has only "My bots", "Chats" and "My apps" in its first group

### Requirement: CLI-182 The console guide teaches a new device
The console guide (CLI-162) SHALL have, after "Open the console", the step "Add a new device": a passkey stays on the device that made it; for another phone or computer, open the console on a device with the passkey, Settings > "Add a device", and scan the QR (it works 5 minutes once); or on the computer run `dalan passkey link` (it asks for the sudo password).

#### Scenario: The steps
- **WHEN** a builder opens `/guide/console`
- **THEN** the last step is "Add a new device" with Settings > "Add a device" and the command `dalan passkey link`

### Requirement: CLI-183 My bots tells a builder about the console
My bots (CLI-24) SHALL show a builder who has no console site a card "Console" with one short line of what it does (AI chat and the terminal of your computer from your phone, one chat per project, only you with your passkey) and the button "Install console" to `/guide/console`. A builder with a console does not see it.

#### Scenario: A builder with bots and no console
- **WHEN** they open My bots
- **THEN** the card and "Install console" are there; after a console exists, they are gone

## MODIFIED Requirements

### Requirement: CLI-142 Add a passkey on this device from My apps
The login card of a site in mode `passkey` in My apps SHALL have the button "Add a device". It SHALL open the site's device page (SITE-61) in a new tab: a browser with the passkey shows the QR there; a browser without it logs in first, and only an owner with no passkey yet may log in with Dalan there (SITE-60).

#### Scenario: The button
- **GIVEN** `vault` is in mode `passkey`
- **WHEN** the owner taps "Add a device" for `vault`
- **THEN** `<vault address>/.dalan/passkey/device` opens in a new tab
