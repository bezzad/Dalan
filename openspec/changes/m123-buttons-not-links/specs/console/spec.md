## ADDED Requirements

### Requirement: CON-42 The console has no bare text link
Every `<a>` of the console page SHALL be an `a.button` or its logo (`a.brand`). The console SHALL NOT have `button.link`. Only the AI's own answer keeps link text (it is content).

#### Scenario: Shell needs a new login
- **GIVEN** an open shell tab whose login expired
- **WHEN** the console asks to log in again
- **THEN** "Log in again" is a small primary button under the terminal
