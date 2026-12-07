## ADDED Requirements

### Requirement: SITE-60 A new passkey only from a passkey or from the computer
When the owner already has a passkey or a console lock (SITE-62), a one-time passkey link SHALL be made only (a) from the device page with a passkey session of the owner (SITE-61), or (b) by `POST /api/sites/passkeys/links` with `"proof"` equal to the proof of one of the owner's console locks. Any other way (a key or a session with no proof, "Log in with Dalan" of SITE-39, the Telegram bot of TG-27) SHALL get 403 `passkey_proof_required` and make no link. An owner with no passkey and no lock gets the link as before (SITE-31).

#### Scenario: The account is taken, the passkey is not
- **GIVEN** the owner of `console` has a passkey on the phone
- **WHEN** someone with the owner's Dalan login asks `POST /api/sites/passkeys/links` with no proof, or opens `/.dalan/passkey/add` on `console`
- **THEN** the answer is 403 `passkey_proof_required`, no link is made, and the audit log has `site.passkey.link_refused`

#### Scenario: The first passkey
- **GIVEN** an owner with no passkey and no lock
- **WHEN** `dalan console setup` asks a link with the key
- **THEN** the link is made as before

#### Scenario: The computer's proof
- **GIVEN** the owner's console is locked with proof P
- **WHEN** the owner asks a link with `"proof":"P"`
- **THEN** the link is made and lives `Sites:PasskeyQrMinutes`; with another proof the answer is 403 `passkey_proof_required`

### Requirement: SITE-61 The device page: a QR for a new device
`/.dalan/passkey/device` on a site in mode `passkey` SHALL need the owner's passkey session on that site; without one it SHALL go to the passkey login with `r=/.dalan/passkey/device`. The page SHALL show, Persian first then English like the passkey page, a QR (made on the server, black on white) of a new one-time link (SITE-31) that lives `Sites:PasskeyQrMinutes` (start 5), the minutes and seconds left, "New code" and "Copy link" buttons, and a field to approve a computer with its code (SITE-62). The link comes from `POST /.dalan/passkey/device` (same origin, the passkey rate limit of SITE-34), with `site.passkey.link` in the audit log ("device page"). When the time is over the QR is hidden and only "New code" stays.

#### Scenario: The desktop of a phone owner
- **GIVEN** the owner is logged in to `console` with the passkey on the phone
- **WHEN** the owner opens Settings > "Add a device" on the phone and scans the QR with the desktop's camera, or opens the link on the desktop
- **THEN** the desktop's register page makes a passkey on the desktop and logs it in

#### Scenario: Five minutes later
- **WHEN** the QR's link is used after `Sites:PasskeyQrMinutes`
- **THEN** it fails with 400 `link_used_or_expired`, and the page shows only "New code"

#### Scenario: No passkey session
- **WHEN** a browser with no passkey session opens `/.dalan/passkey/device`, or posts to it
- **THEN** the page goes to `/.dalan/passkey?r=%2F.dalan%2Fpasskey%2Fdevice`; the post gets 401 `passkey_required`

### Requirement: SITE-62 The console lock
`POST /api/sites/console/lock` (builder, key or session) with `{"site","proof","tunnel"}` SHALL lock the owner's site to one computer: Dalan keeps only the SHA-256 of the proof and of the tunnel token. The answer SHALL be `{"locked":true}` when the site's lock already has this proof (the tunnel token is renewed), or when the owner has no passkey and no lock (the first lock). Else it SHALL be 202 with `{"locked":false,"code","approve_url","expires_at"}`: a six-digit code, the same for the same proof while it lives `Sites:PasskeyQrMinutes`, and the device page of the site. A device with the owner's passkey session SHALL approve it by `POST /.dalan/passkey/approve {"code"}` on any of the owner's passkey sites; then the site's lock is that proof and token (an older lock of the site goes). Each lock and approval is in the audit log (`site.console.lock`) and in the owner's inbox. A session (SITE-04) SHALL get a locked site only with `"locks":{"<site>":"<tunnel token>"}` of that lock; else 403 `console_locked`. `GET /api/sites` SHALL show `"locked"` for each site.

#### Scenario: Another computer takes the console name
- **GIVEN** `console` is locked to the owner's PC
- **WHEN** someone with the owner's key runs `dalan console setup --name console` on another computer
- **THEN** the lock answer is 202 with a code, the tunnel gets 403 `console_locked`, and `console` stays on the owner's PC

#### Scenario: A new computer, approved with the phone
- **GIVEN** the owner's old PC is gone and the phone has the passkey
- **WHEN** the owner runs setup on the new PC, opens the device page on the phone and types the code
- **THEN** the lock moves to the new PC and its tunnel goes online

#### Scenario: A wrong code
- **WHEN** a passkey session posts a code that is not live
- **THEN** the answer is 400 `code_not_found` and the lock does not change

## MODIFIED Requirements

### Requirement: SITE-31 Registration only with a one-time link
A passkey SHALL be added only with a link from `POST /api/sites/passkeys/links` (builder; body `{"site":"vault","proof":"<optional>"}`, else the owner's first site) or from the device page (SITE-61): `<site address>/.dalan/passkey/register#<token>`. The token SHALL be random, kept only as its SHA-256 hash, live `Sites:PasskeyLinkMinutes` (start 15; `Sites:PasskeyQrMinutes` for a link made with the proof or on the device page) and work once. Another user's site gets 404 `site_not_found`, a caller with no site 409 `no_site`, and an owner who needs the proof 403 `passkey_proof_required` (SITE-60). A finished registration also starts a session. The answer of `POST /api/sites/passkeys/links` SHALL also hold `"qr"`: the link as a QR in text (half blocks), for a terminal.

#### Scenario: The link works once
- **GIVEN** a link of the owner of `vault`
- **WHEN** a passkey is registered with it, and then the same link is used again
- **THEN** the first registration is saved; the second gets 400 `link_used_or_expired`

#### Scenario: An old link, or another owner's site
- **WHEN** the link is older than its life, or it is opened on a site of another owner
- **THEN** the registration fails with 400 `link_used_or_expired` and no passkey is saved

### Requirement: SITE-39 Add this device with the Dalan login
Only for an owner with no passkey and no lock (SITE-60): `/.dalan/passkey/add?r=<path>` SHALL start Dalan's login as SITE-26 does; the passkey page goes there by itself for a browser with no device mark (SITE-55). Back on `/.dalan/callback`, the proxy SHALL check that the user is the owner, make a one-time link (SITE-31) and send the browser to `/.dalan/passkey/register?r=<path>#<token>`, with no login cookie; a failed check shows `login_failed`. For an owner with a passkey or a lock, `/.dalan/passkey/add` SHALL show the page `passkey_proof_required`: "Open this site on a device that has your passkey, then Settings > Add a device".

#### Scenario: The owner adds the iPhone
- **GIVEN** `vault` is in mode `passkey`, its owner has no passkey yet and just logged in on Dalan in this browser
- **WHEN** the owner opens `vault` on an iPhone, is sent through Dalan's authorize step and back to `/.dalan/callback`
- **THEN** the browser goes to `/.dalan/passkey/register?r=%2Fnotes#<token>`, the passkey made there is saved, and the next request reaches the site

#### Scenario: The owner already has a passkey
- **GIVEN** the owner of `vault` has a passkey on the phone
- **WHEN** a desktop opens `/.dalan/passkey/add?r=%2F`
- **THEN** the page says to add the device from a device that has the passkey, and no Dalan login starts

### Requirement: SITE-55 The passkey page asks at once, and has no public door
`/.dalan/passkey` SHALL be the login page in every browser: it asks for the passkey as soon as it loads, with no tap where the browser allows it, and has no "Add this device". When that try finds no passkey or is cancelled, a browser with no device mark (SITE-54) SHALL go on by itself to Dalan's login of SITE-39 with the same `r` only when the owner has no passkey and no lock; else the page stays with "Try again" and the line "A new device? Open this site on a device that has your passkey, then Settings > Add a device." A browser with the mark shows "Try again", and "Log in with Dalan" only when SITE-39 is open.

#### Scenario: The browser has the passkey but no mark
- **GIVEN** Chrome's password manager holds the owner's passkey and this browser has no mark
- **WHEN** the owner opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the page asks for the passkey at once, logs in with it and goes to `/notes`, never to the add page

#### Scenario: A stranger
- **WHEN** a visitor with no passkey of the owner's and no mark opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the try finds nothing; when the owner has no passkey yet the browser goes to `/.dalan/passkey/add?r=%2Fnotes` and Dalan's login lets only the owner through (SITE-41); when the owner has one, the page stays with "Try again" and the new-device line, and no Dalan login starts

#### Scenario: A browser that has a passkey
- **GIVEN** the owner logged in with a passkey in this browser before, and the session ended
- **WHEN** the owner opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the page asks for the passkey at once, and it has no "Add this device"

#### Scenario: A browser with the mark, cancelled
- **GIVEN** the browser has the mark and the owner has a passkey
- **WHEN** the owner cancels the passkey window
- **THEN** the page stays, with "Try again" and no "Log in with Dalan"
