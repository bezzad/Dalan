## ADDED Requirements

### Requirement: CLI-142 Add a passkey on this device from My apps
The login card of a site in mode `passkey` in My apps SHALL have the button "Add a passkey on this device". It SHALL call `POST /api/sites/passkeys/links` with the site and open the link it gets in the same tab, so the system window saves the passkey on this device (SITE-31).

#### Scenario: The button
- **GIVEN** `vault` is in mode `passkey`
- **WHEN** the owner taps "Add a passkey on this device" for `vault`
- **THEN** the page asks a link for `vault` and opens it

## MODIFIED Requirements

### Requirement: CLI-139 Passkey switch in My apps
The login card of each site in My apps SHALL have the switch "Only me, with my passkey" (SITE-29). Turning it on SHALL turn off "Visitors log in with Dalan first", and the other way round. The note SHALL say that the owner adds a passkey on each device with "Add this device" on the site's login page or the button of CLI-142; `dalan passkey link` stays for the terminal.

#### Scenario: The switch
- **WHEN** the owner turns on "Only me, with my passkey" for `vault`
- **THEN** the page calls `PUT /api/sites/{id}/login` with mode `passkey`, and the Dalan login switch shows off
