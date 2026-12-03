## ADDED Requirements

### Requirement: SITE-54 The device mark of a browser with a passkey
After a passkey login (SITE-30) or a new passkey (SITE-31, SITE-39) on a site host, the answer SHALL also set the cookie `__Host-dalan_passkey_device`: host-only, `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, alive `Sites:PasskeyDeviceDays` (start 400). It SHALL only choose the first page of SITE-55 and never open the site.

#### Scenario: The mark after a login
- **WHEN** the owner of `vault` logs in with the passkey
- **THEN** the answer sets `__Host-dalan_passkey_device` with `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/` and no `Domain`

#### Scenario: The mark alone opens nothing
- **GIVEN** a browser has the mark of `vault` but no passkey session
- **WHEN** it opens `/notes`
- **THEN** it is sent to `/.dalan/passkey?r=%2Fnotes` and the agent gets nothing

### Requirement: SITE-55 The passkey page asks at once, and has no public door
`/.dalan/passkey` with the device mark (SITE-54) SHALL be the login page: it asks for the passkey as soon as it loads, with no tap where the browser allows it, and has no "Add this device"; after a failed try it shows "Try again" and "Log in with Dalan" (`/.dalan/passkey/add`). Without the mark it SHALL show no page and go straight to Dalan's login of SITE-39 with the same `r`.

#### Scenario: A stranger
- **GIVEN** `vault` is in mode `passkey`
- **WHEN** a visitor with no session and no mark opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** they go straight to Dalan's authorize step, which lets only the owner through (SITE-41), and the agent gets nothing

#### Scenario: A browser that has a passkey
- **GIVEN** the owner logged in with a passkey in this browser before, and the session ended
- **WHEN** the owner opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the page asks for the passkey at once, and it has no "Add this device"

### Requirement: SITE-56 Add a passkey for this device
The page SITE-39 leads to SHALL be "Add a passkey for this device": it opens the system window as soon as it loads, where the browser allows it, and on a site in mode `passkey` it has "I have a passkey on another device", which is the passkey login of SITE-30.

#### Scenario: A passkey on another device
- **GIVEN** the owner came back from Dalan's login to the add page of `vault`
- **WHEN** the owner picks "I have a passkey on another device" and signs with a passkey of theirs
- **THEN** the session is set as in SITE-30, with the device mark, and the next request reaches the site

## MODIFIED Requirements

### Requirement: SITE-39 Add this device with the Dalan login
`/.dalan/passkey/add?r=<path>` SHALL start Dalan's login as SITE-26 does; the passkey page goes there by itself for a browser with no device mark (SITE-55). Back on `/.dalan/callback`, the proxy SHALL check that the user is the owner, make a one-time link (SITE-31) and send the browser to `/.dalan/passkey/register?r=<path>#<token>`, with no login cookie; a failed check shows `login_failed`.

#### Scenario: The owner adds the iPhone
- **GIVEN** `vault` is in mode `passkey` and its owner just logged in on Dalan in this browser
- **WHEN** the owner opens `vault` on a new iPhone, is sent through Dalan's authorize step and back to `/.dalan/callback`
- **THEN** the browser goes to `/.dalan/passkey/register?r=%2Fnotes#<token>`, the passkey made there is saved, and the next request reaches the site
