## ADDED Requirements

### Requirement: AGT-33 The update also updates the file the user types
`dalan update`, the launcher's start (`dalan start`) and each healthy switch to an update (AGT-30) SHALL replace the `dalan`
file that runs them, when it is outside the versions folder and older than the version `current` names, with that version's
checked file. The swap SHALL be atomic (a copy next to it, then a rename; on Windows the running file is renamed to `.old`
first). When it cannot be written, the agent SHALL say so in one line and go on.

#### Scenario: Old first copy
- **GIVEN** `~/.local/bin/dalan` is 1.116.0 and `current` names 2.9.0
- **WHEN** the user runs `dalan update` and the server's release is 2.9.0
- **THEN** nothing is downloaded, `~/.local/bin/dalan` becomes the 2.9.0 file, and the next `dalan update` runs 2.9.0

#### Scenario: Automatic update
- **GIVEN** the launcher `~/.local/bin/dalan` runs 2.9.0 and switches to 2.10.0
- **WHEN** 2.10.0 opens its tunnel in its time
- **THEN** `~/.local/bin/dalan` becomes the 2.10.0 file

#### Scenario: Same or newer file
- **WHEN** the file is not older than `current`, or it is inside the versions folder
- **THEN** it is not touched
