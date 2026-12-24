## ADDED Requirements

### Requirement: CLI-206 Links to a console carry the language
A link or button of Dalan that opens a site in login mode `passkey`, or one of its passkey pages, SHALL carry the language the user sees on Dalan as `lang=fa` or `lang=en` (SITE-75), before any `#`. A link to any other site SHALL stay as it is. After Dalan's login for a site, the way back to `/.dalan/callback` SHALL have the language only when the user chose one on Dalan.

#### Scenario: Open the console
- **GIVEN** a user who reads Dalan in Persian and has the console `https://mypc.dalans.ir`
- **WHEN** they press "Open console" in My consoles, the console guide or a chat's header
- **THEN** `https://mypc.dalans.ir/.dalan/passkey/open?lang=fa` opens in a new tab

#### Scenario: Add a device
- **WHEN** the same user presses "Add a device"
- **THEN** `https://mypc.dalans.ir/.dalan/passkey/device?lang=fa` opens

#### Scenario: A one-time link
- **WHEN** a bot's check leads to `https://mypc.dalans.ir/.dalan/passkey/bot#<token>`
- **THEN** the browser goes to `https://mypc.dalans.ir/.dalan/passkey/bot?lang=fa#<token>`

#### Scenario: Another app
- **WHEN** the way back of a login is not `/.dalan/callback`
- **THEN** its address is not changed

#### Scenario: The cookie list
- **WHEN** `/privacy-preferences` is opened
- **THEN** it lists the cookie `__Secure-dalan_lang` and what it keeps

## MODIFIED Requirements

### Requirement: CLI-198 Product pictures of the console
The pictures of Dalan Console on the site SHALL be taken from the real console and Dalan pages with made-up data, in CI, in both languages and both themes. `client/public/console-shots/shots.json` SHALL name each one with its size and alt text; each file SHALL be a local WebP of exactly that size. All together SHALL stay under 5 MB, and one under 200 KB. A picture SHALL show the language of its page only: a passkey page (SITE-75) in English for `en` and in Persian for `fa`. They SHALL show no real person, account, address or project.

#### Scenario: Files and list agree
- **WHEN** the client tests read the folder
- **THEN** each name in the list has its four files (`en`, `fa`, `light`, `dark`) with the size in the list, and there is no other picture

#### Scenario: Alt texts
- **WHEN** the alt texts are read
- **THEN** each picture has one in Persian and one in English, with no full stop, no "VPN" and no name of the country in English

#### Scenario: Taken again
- **WHEN** a pull request changes the console's page, a passkey page or its texts, or the demo data
- **THEN** the `ui-test` workflow makes the pictures again by itself and gives them as the artifact `console-shots`
