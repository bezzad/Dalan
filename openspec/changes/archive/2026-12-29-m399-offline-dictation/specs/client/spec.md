## ADDED Requirements

### Requirement: CLI-221 Dictate a draft offline

A visited chat SHALL reopen offline for drafting. The installed app SHALL reopen the latest visited chat offline. Dictation SHALL show live words from saved scripts and verified speech files without requesting them from the server. Missing or damaged files SHALL be explained. Text SHALL stay in the CLI-88 draft until the user sends it. Logout or known session expiry SHALL clear offline chat access.

#### Scenario: Dictate again offline
- **GIVEN** dictation has worked in a bot chat and the browser has kept the files
- **WHEN** the person reloads that chat offline and starts dictation
- **THEN** words appear before Stop, and the draft can be opened from the installed app and survives reconnecting without a send

#### Scenario: Files unavailable offline
- **GIVEN** a visited chat without a complete verified speech pack
- **WHEN** the person tries dictation offline
- **THEN** the composer shows a short message to connect for the files and keeps the existing draft
