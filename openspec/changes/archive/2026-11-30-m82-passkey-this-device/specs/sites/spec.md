## ADDED Requirements

### Requirement: SITE-39 Add this device with the Dalan login
The passkey login page (SITE-29) SHALL have "Add this device": `/.dalan/passkey/add?r=<path>` starts Dalan's login as SITE-26 does. Back on `/.dalan/callback`, the proxy SHALL check that the user is the owner, make a one-time link (SITE-31) and send the browser to `/.dalan/passkey/register?r=<path>#<token>`, with no login cookie; a failed check shows `login_failed`.

#### Scenario: The owner adds the iPhone
- **GIVEN** `vault` is in mode `passkey` and its owner just logged in on Dalan in this browser
- **WHEN** the owner taps "Add this device", is sent through Dalan's authorize step and back to `/.dalan/callback`
- **THEN** the browser goes to `/.dalan/passkey/register?r=%2Fnotes#<token>`, the passkey made there is saved, and the next request reaches the site

### Requirement: SITE-41 Dalan's login for "Add this device"
Dalan's authorize step (AUTH-41) SHALL take the proxy's return of a site in mode `passkey` only for the site's owner, with no consent screen; any other user gets 403 `owner_only`. When this browser's Dalan session started more than `Sites:PasskeyAddLoginMinutes` (start 5) ago, the answer SHALL be 401 `fresh_login_required`, and Dalan's page asks for the login again.

#### Scenario: Another user
- **WHEN** a Dalan user who does not own `vault` goes through "Add this device"
- **THEN** Dalan's authorize step answers 403 `owner_only`, and no link is made

#### Scenario: An old Dalan login
- **GIVEN** the owner's Dalan session in this browser started 6 minutes ago
- **WHEN** the owner goes through "Add this device"
- **THEN** Dalan's authorize step answers 401 `fresh_login_required`; after a new login it goes on

### Requirement: SITE-40 The owner hears of every new passkey
Each added passkey (SITE-31, SITE-39) SHALL put a notice in the owner's inbox (NTF-12; pushed, else SMS, NTF-13) with the site, the device name and the visitor's address, linking to My apps. A notice that fails SHALL not undo the passkey.

#### Scenario: A new passkey
- **WHEN** a passkey named `iPhone` is added on `vault` from `5.6.7.8`
- **THEN** the owner's inbox has a notice that names `vault`, `iPhone` and `5.6.7.8`
