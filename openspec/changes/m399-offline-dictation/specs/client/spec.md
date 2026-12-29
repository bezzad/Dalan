## ADDED Requirements

### Requirement: CLI-221 Dictate a draft offline

A previously visited bot chat SHALL open offline for local drafting. The installed Dalan app SHALL offer that composer on its start page for the most recently visited chat. After a successful speech download, dictation SHALL show live words using saved scripts and verified speech files, with no network access for speech. Missing or damaged files SHALL show a short message offline. Text SHALL stay in the CLI-88 draft. Reconnecting SHALL require an explicit send. Local logout or a known expired session SHALL clear access to offline composers.

#### Scenario: Dictate again offline
- **GIVEN** dictation has worked in a bot chat and the browser has kept the files
- **WHEN** the person reloads that chat offline and starts dictation
- **THEN** words appear before Stop, and the draft can be opened from the installed app and survives reconnecting without a send

#### Scenario: Files unavailable offline
- **GIVEN** a visited chat without a complete verified speech pack
- **WHEN** the person tries dictation offline
- **THEN** the composer shows a short message to connect for the files and keeps the existing draft
