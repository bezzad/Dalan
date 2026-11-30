## ADDED Requirements

### Requirement: SITE-42 A passkey that is already there
When the browser refuses a new passkey with `InvalidStateError` (the password manager already holds one of the owner's passkeys, listed in `excludeCredentials`), the add-passkey page SHALL say so in Persian and English: log in with that passkey, or pick another password manager.

#### Scenario: Chrome already has the owner's passkey
- **GIVEN** Chrome's password manager holds a passkey of the owner of `vault`
- **WHEN** the owner adds a passkey on `vault` and picks Chrome
- **THEN** the page says that this password manager already has a passkey, not "It did not work"
