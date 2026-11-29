## ADDED Requirements

### Requirement: CLI-131 Cookie notice
Until the person makes a choice on this browser, every screen but a bot's chat (`/@<bot>`) and `/privacy-preferences` SHALL show a small pill at the bottom in the middle: "We use cookies", a gear that opens `/privacy-preferences`, ✕ (Reject: required only) and ✓ (Accept all). The choice SHALL be kept on this browser (`dalan.consent`). The pill SHALL follow the language and theme and fit a phone.

#### Scenario: First visit
- **GIVEN** a browser with no choice kept
- **WHEN** the landing page, a public page, the login screen or the dashboard is shown
- **THEN** the pill shows; it does not show in a bot's chat or on `/privacy-preferences`

#### Scenario: A choice hides it
- **WHEN** the person presses ✕ or ✓
- **THEN** `dalan.consent` is `required` or `all`, and the pill is not shown again on this browser

#### Scenario: A browser that keeps nothing
- **GIVEN** storage that fails (private mode)
- **WHEN** the person presses ✓
- **THEN** the pill hides for this page load and shows again on the next

### Requirement: CLI-132 Privacy preferences page
`/privacy-preferences` SHALL be a public page, linked from the footer, with Reject all and Accept all, a Required group that is always on, and an Optional group. Every cookie or key it names SHALL be one the code really sets, and every cookie of dalanet.ir and key of the client SHALL be named. While Dalan sets nothing optional, the Optional group SHALL say so.

#### Scenario: Only what is used
- **WHEN** the page lists cookies and keys
- **THEN** each is set by the server or the client, none is missing, and no analytics, advertising or tracking item is listed

#### Scenario: Required items open
- **WHEN** Sign-in, Security or Preferences is opened
- **THEN** it shows each cookie or key and what it keeps, in both languages

#### Scenario: Buttons keep the choice
- **WHEN** Accept all is pressed on the page
- **THEN** `dalan.consent` is `all`, a toast says it was saved, and the Optional switch shows on
