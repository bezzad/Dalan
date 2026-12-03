## MODIFIED Requirements

### Requirement: SITE-54 The device mark of a browser with a passkey
After a passkey login (SITE-30) or a new passkey (SITE-31, SITE-39) on a site host, the answer SHALL also set the cookie `__Host-dalan_passkey_device`: host-only, `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, alive `Sites:PasskeyDeviceDays` (start 400). It SHALL only decide what a failed try on the page of SITE-55 shows, and never open the site.

#### Scenario: The mark after a login
- **WHEN** the owner of `vault` logs in with the passkey
- **THEN** the answer sets `__Host-dalan_passkey_device` with `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/` and no `Domain`

#### Scenario: The mark alone opens nothing
- **GIVEN** a browser has the mark of `vault` but no passkey session
- **WHEN** it opens `/notes`
- **THEN** it is sent to `/.dalan/passkey?r=%2Fnotes` and the agent gets nothing

### Requirement: SITE-55 The passkey page asks at once, and has no public door
`/.dalan/passkey` SHALL be the login page in every browser: it asks for the passkey as soon as it loads, with no tap where the browser allows it, and has no "Add this device". When that try finds no passkey or is cancelled, a browser with no device mark (SITE-54) SHALL go on by itself to Dalan's login of SITE-39 with the same `r`; a browser with the mark shows "Try again" and "Log in with Dalan".

#### Scenario: The browser has the passkey but no mark
- **GIVEN** Chrome's password manager holds the owner's passkey and this browser has no mark
- **WHEN** the owner opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the page asks for the passkey at once, logs in with it and goes to `/notes`, never to the add page

#### Scenario: A stranger
- **WHEN** a visitor with no passkey of the owner's and no mark opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the try finds nothing, the browser goes to `/.dalan/passkey/add?r=%2Fnotes` and Dalan's login lets only the owner through (SITE-41)

#### Scenario: A browser that has a passkey
- **GIVEN** the owner logged in with a passkey in this browser before, and the session ended
- **WHEN** the owner opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the page asks for the passkey at once, and it has no "Add this device"

#### Scenario: A browser with the mark, cancelled
- **GIVEN** the browser has the mark
- **WHEN** the owner cancels the passkey window
- **THEN** the page stays, with "Try again" and "Log in with Dalan"

### Requirement: SITE-56 Add a passkey for this device
The page SITE-39 leads to SHALL be "Add a passkey for this device": it opens the system window as soon as it loads, where the browser allows it. On a site in mode `passkey`, when the password manager refuses because it already holds one of the owner's passkeys (`InvalidStateError`), the page SHALL log in with that passkey (SITE-30) at once instead of showing an error.

#### Scenario: The password manager already has the passkey
- **GIVEN** Chrome's password manager holds a passkey of the owner of `vault`
- **WHEN** the add page of `vault` asks for a new passkey and Chrome refuses with `InvalidStateError`
- **THEN** the page logs in with the passkey Chrome has and goes on to the site, with no error shown

#### Scenario: A passkey on another device
- **GIVEN** the owner's only passkey is on their phone
- **WHEN** the owner opens `vault` on a computer and the passkey window of SITE-55 offers the phone, and the owner signs with it
- **THEN** the session is set as in SITE-30, with the device mark, and the add page is never shown

### Requirement: SITE-42 A passkey that is already there
On a site not in mode `passkey` (a link from a bot or the terminal), when the browser refuses a new passkey with `InvalidStateError` (the password manager already holds one of the owner's passkeys, listed in `excludeCredentials`), the add-passkey page SHALL say so in Persian and English: log in with that passkey, or pick another password manager. On a site in mode `passkey`, SITE-56 applies.

#### Scenario: Chrome already has the owner's passkey
- **GIVEN** Chrome's password manager holds a passkey of the owner of `vault`, which is not in mode `passkey`
- **WHEN** the owner adds a passkey on `vault` with a link and picks Chrome
- **THEN** the page says that this password manager already has a passkey, not "It did not work"
