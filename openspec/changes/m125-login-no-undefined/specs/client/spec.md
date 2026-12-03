## ADDED Requirements

### Requirement: CLI-172 The login screen shows an error only when there is one
The login screen SHALL show an error text only for a real text key. A button that opens the login (a guide's "Log in", the landing page) SHALL NOT pass its click event as an error. After the login the person SHALL be back on the page they came from (CLI-63).

#### Scenario: Log in from a guide
- **GIVEN** a visitor, not logged in, on `/guide/bot` step 2
- **WHEN** they press "Log in"
- **THEN** the login screen shows no error, and after the login the guide opens at the same address

#### Scenario: A return address that leaves the site
- **GIVEN** `?next=//evil.example`
- **WHEN** the login finishes
- **THEN** the address is ignored (CLI-63)
