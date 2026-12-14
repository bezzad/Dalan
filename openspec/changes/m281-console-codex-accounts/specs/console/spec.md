## ADDED Requirements

### Requirement: CON-271 A Claude chat lists the Codex accounts
While Codex is on, a Claude chat's account menu SHALL list the Codex accounts last, under "Codex (GPT)", each with the
code icon, its name and one grey line (no usage data for Codex, or "not signed in"); This PC SHALL be listed only while
it is the chat's Codex account. A pick SHALL move the chat to Codex on that account, from its next message, and SHALL
show as done only when the console's state says Codex and that account (CON-95). While Claude answers, a pick SHALL ask
to stop first and change nothing. A new chat SHALL only keep the pick. The app's default SHALL NOT change.

#### Scenario: Move a chat to Codex
- **GIVEN** an idle Claude chat and a Codex account `gpt`
- **WHEN** the owner opens the chat's account menu and taps `gpt` under "Codex (GPT)"
- **THEN** the rings wait with a skeleton, the console gets the Codex account and the engine, and the chat goes on with Codex on `gpt`
- **AND** new sessions still start on the app's default

#### Scenario: While Claude answers
- **GIVEN** a Claude chat while Claude answers
- **WHEN** the owner taps a Codex account
- **THEN** an error says to stop the answer first and the chat stays on Claude
