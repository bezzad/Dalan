## ADDED Requirements

### Requirement: CON-88 A session card shows its account
A session card on the Sessions page SHALL show, after its project, a badge with the Claude account the session runs
on: the account's name, or the default account's when the session has none of its own, and "This PC" for the PC's own
sign-in; the account's label SHALL be in its tooltip. When the session runs on a local model (an open chat's pick, else its last
answer's model), the badge SHALL show that model's name instead, in blue.

#### Scenario: Own account and default
- **GIVEN** a session that last ran on `work` and another with no account of its own, and the default account `pc`
- **WHEN** the owner opens the Sessions page
- **THEN** the first card's account badge reads `work` and the second's reads "This PC"

#### Scenario: Local model
- **GIVEN** a session whose last answer came from the local model `gemma4:latest`, on the account `personal`
- **WHEN** the owner opens the Sessions page
- **THEN** its badge reads `gemma4:latest` in blue, not `personal`

#### Scenario: Local model before the first answer
- **GIVEN** an open chat on `personal` that picks the local model `gemma4:latest` and has no answer yet
- **WHEN** the owner opens the Sessions page
- **THEN** its badge reads `gemma4:latest` in blue

#### Scenario: Account label
- **GIVEN** a session on an account with a label
- **WHEN** the owner points at its badge
- **THEN** the tooltip shows the label

### Requirement: CON-89 A session card's rows and actions
A session card SHALL have two rows, the title and then the states, both starting at the page's start side in both
languages. Archive and Delete SHALL be centred on the card's height with a gap of at least 12 px between them.

#### Scenario: Persian title
- **GIVEN** a session with a Persian title on the English page
- **WHEN** the owner opens the Sessions page
- **THEN** the title and the states start at the same left edge, and Archive and Delete are centred on the card
