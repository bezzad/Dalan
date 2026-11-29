## ADDED Requirements

### Requirement: CLI-131 Cookie notice
Until the person makes a choice on this browser, every screen but a bot's chat (`/@<bot>`) and `/privacy-preferences` SHALL show a small pill at the bottom in the middle: "We use cookies" with three round buttons: a gear (opens `/privacy-preferences`), ✕ (Reject: required only) and ✓ (Accept all). ✕ and ✓ SHALL keep the choice on this browser (`dalan.consent`: `required` or `all`) and hide the pill. When the browser keeps nothing (private mode), the pill SHALL hide for this page load and come back on the next. The pill SHALL follow the language and theme and fit a phone.

#### Scenario: First visit
- **GIVEN** a browser with no choice kept
- **WHEN** the landing page, a public page, the login screen or the dashboard is shown
- **THEN** the pill shows; it does not show in a bot's chat or on `/privacy-preferences`

#### Scenario: A choice hides it
- **WHEN** the person presses ✕ or ✓
- **THEN** `dalan.consent` is `required` or `all`, and the pill is not shown again on this browser

### Requirement: CLI-132 Privacy preferences page
`/privacy-preferences` SHALL be a public page: a title, one line that links the privacy page, and one card "Choose how we use your data" with "Your choices" and two buttons, Reject all and Accept all, which keep the choice (CLI-131) and show a toast. A Required group SHALL show an "Always on" switch that cannot be turned off and three items that open to show what they keep: Sign-in (the session and refresh cookies), Security (the trusted-device cookie and the GitHub and Google login cookies) and Preferences (theme, language, calendar, this choice, the returning-browser mark, unsent drafts, the app's offline files). An Optional group SHALL say honestly that Dalan sets no optional cookie (no analytics, advertising or tracking; page views are counted without a cookie, CLI-113) and its switch SHALL show the kept choice and cannot be changed while the group is empty. Every name of a cookie or key on the page SHALL be one the code really uses. The footer SHALL link the page.

#### Scenario: Only what is used
- **WHEN** the page lists cookies and keys
- **THEN** each one is set by the server or the client code, and no analytics or advertising item is listed

#### Scenario: Buttons keep the choice
- **WHEN** Accept all is pressed on the page
- **THEN** `dalan.consent` is `all`, a toast says it was saved, and the Optional switch shows on
