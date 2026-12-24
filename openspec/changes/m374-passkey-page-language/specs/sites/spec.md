## ADDED Requirements

### Requirement: SITE-75 A passkey page is in one language
Each page under `/.dalan/passkey` (login, add a passkey, add a device, bot check) SHALL be in one language, `fa` or `en`: `lang`, `dir` and every text, with no text of the other one in the answer, also not hidden. The language SHALL be the first of: `lang` in the address, the cookie `__Secure-dalan_lang`, `Accept-Language` (English when it comes first, else Persian). Any other value SHALL be ignored. A `lang` in the address SHALL be kept in the cookie. In Persian, Latin names SHALL be isolated.

#### Scenario: One language
- **WHEN** any of the four pages is asked in English, and then in Persian
- **THEN** the English answer has no Persian letter, and the Persian one has none of the English texts

#### Scenario: The order
- **GIVEN** a browser that sends `Accept-Language: en`
- **WHEN** it opens `/.dalan/passkey?lang=fa`, then `/.dalan/passkey`, then `/.dalan/passkey?lang=en`
- **THEN** the pages are Persian, Persian (the kept choice) and English

#### Scenario: Another value
- **WHEN** `lang` or the cookie is `FA`, `de`, empty, or given twice
- **THEN** it is ignored, and no cookie is set

#### Scenario: The cookie
- **WHEN** a `GET` under `/.dalan/passkey` has `lang=fa`
- **THEN** the answer sets `__Secure-dalan_lang=fa`: host-only, `Path=/.dalan`, `Secure`, `HttpOnly`, `SameSite=Lax`, for `Sites:PasskeyDeviceDays`

#### Scenario: The site never gets the cookie
- **WHEN** a request to the site holds `__Secure-dalan_lang`
- **THEN** the agent gets the request without it

#### Scenario: Open the site in a language
- **WHEN** a browser opens `/.dalan/passkey/open?lang=fa`
- **THEN** the language is kept and the browser goes to `/`, with no passkey asked when it has a session

#### Scenario: The way back from Dalan's login
- **WHEN** `/.dalan/callback` (SITE-39) has `lang=fa`
- **THEN** the add page is Persian, unless this host already keeps a choice

#### Scenario: The link for another device
- **WHEN** `POST /.dalan/passkey/device` is asked with `{"lang":"fa"}`, or by a browser that keeps `fa`
- **THEN** the link is `/.dalan/passkey/register?lang=fa#<token>`; `links` holds the same one-time link and its QR for both languages; with no known language `url` has no `lang`

### Requirement: SITE-76 The language button of a passkey page
Each page of SITE-75 SHALL have a round button with a globe, a title and a label that names the other language. A press SHALL switch the page in place and keep the choice (SITE-75). It SHALL keep the one-time link's token, the typed name or code, the QR and its time, and any message shown, now in the other language. It SHALL make no new link and SHALL NOT ask for the passkey again. When the other language cannot be read, the page SHALL stay as it is and say so.

#### Scenario: On the add page
- **GIVEN** the add page opened with a token, and the name "My phone" typed
- **WHEN** the button is pressed, and then the passkey is made
- **THEN** the texts, `lang` and `dir` changed, the name stayed, the passkey window opened only for the owner's own press, and the token was sent

#### Scenario: On the device page
- **WHEN** the button is pressed
- **THEN** the QR and Copy link hold the same one-time link in the new language, and no second link was made

#### Scenario: On a phone
- **WHEN** the page is 390px or 320px wide, in either language and theme
- **THEN** nothing scrolls sideways, and at 390px each button's words are on one line

## MODIFIED Requirements

### Requirement: SITE-59 A Windows hint on the add-passkey page
The add-passkey page (SITE-31) SHALL show a Windows Hello hint, in the language of the page (SITE-75), under the error when the
owner's own try fails in the browser on Windows (cancelled, timed out or refused, not an answer of Dalan): pick
"Windows Hello"; with no such choice, set a Windows PIN first (Settings > Accounts > Sign-in options), or open a new
link in Edge. Other systems and the login page SHALL NOT show it.

#### Scenario: Windows with no Windows Hello
- **GIVEN** the add-passkey page in Chrome on Windows
- **WHEN** the owner presses "Make the passkey" and the browser refuses it
- **THEN** the error and the Windows Hello hint are shown

#### Scenario: Another system
- **WHEN** the same happens on a Mac or a phone
- **THEN** only the error is shown

### Requirement: SITE-61 The device page: a QR for a new device
`/.dalan/passkey/device` on a site in mode `passkey` SHALL need the owner's passkey session on that site. It SHALL show a QR (made on the server, black on white) of a new one-time link (SITE-31) that lives `Sites:PasskeyQrMinutes` (start 5), the time left, "New code", "Copy link", and a field to approve a computer (SITE-62). The link comes from `POST /.dalan/passkey/device` (same origin, SITE-34) and is in the audit log.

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

#### Scenario: The page in two languages
- **WHEN** the device page opens in Persian or in English
- **THEN** all its texts are in that one language (SITE-75), and the audit log of its link says "device page"
