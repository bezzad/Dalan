## ADDED Requirements

### Requirement: SITE-59 A Windows hint on the add-passkey page
The add-passkey page (SITE-31) SHALL show a Windows Hello hint, in Persian and English, under the error when the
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
