## MODIFIED Requirements

### Requirement: CON-464 A button opens Claude's own usage page
The card of a Claude account with a subscription plan SHALL have a button, in one row with the plan page's (CON-450), that opens the setting `usage_page_claude` (default `https://claude.ai/settings/usage`) in a new tab. In the installed console the row SHALL have CON-477's button in its place. The address SHALL change only on the PC, with `dalan console usage-page claude`, under the rules of CON-451. The console SHALL never read, show or use a reset offer of Claude.

#### Scenario: Open it
- **GIVEN** the console in a browser tab
- **WHEN** the owner presses the button of the Claude account `work`
- **THEN** Claude's usage settings open in a new tab, and the console stays where it was

#### Scenario: On a phone
- **WHEN** the two buttons do not fit one line
- **THEN** the second one goes under the first, whole and inside the card

#### Scenario: No address
- **WHEN** the owner runs `dalan console usage-page claude none`
- **THEN** no card has the button

#### Scenario: Other accounts
- **GIVEN** a Codex account, and a Claude account signed in with an API key
- **THEN** neither has the button

## ADDED Requirements

### Requirement: CON-477 The installed console copies the address of Claude's usage page
When the console runs as an installed app (`display-mode: standalone`, or iOS's `navigator.standalone`), the button of CON-464 SHALL be "Copy link": it copies the address in `usage_page_claude` as it is, says so in a toast, and SHALL never open the page. A short note beside it SHALL say where to open the address: Safari on an iPhone or iPad, the browser on any other system. When the copy fails, an error toast SHALL say so and the address SHALL show in the card, selected, left to right, for the owner to copy.

#### Scenario: On an iPhone
- **GIVEN** the console opened from an iPhone's home screen
- **WHEN** the owner presses "Copy link" of the Claude account `work`
- **THEN** `https://claude.ai/settings/usage` is in the clipboard, a toast says it was copied, and no page opens
- **AND** the note says "Open it in Safari"

#### Scenario: Installed on another system
- **GIVEN** the console installed on an Android phone or a computer
- **THEN** the button is the same and the note says "Open it in your browser"

#### Scenario: The clipboard refuses
- **WHEN** the browser does not let the page copy
- **THEN** an error toast says it was not copied, and the card shows the whole address, selected

#### Scenario: A browser tab
- **GIVEN** the console in a browser tab, on a phone or a computer
- **THEN** the card has the button of CON-464 and no "Copy link"
