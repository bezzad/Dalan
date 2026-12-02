## ADDED Requirements

### Requirement: AGT-25 Launcher and versions
`dalan start` (the service, AGT-14) SHALL be a launcher on every system: it runs the file named by `current` in `<local app data>/dalan/versions/<version>/` as `dalan run`, and after an error exit starts it again, waiting 1 s, then twice as long up to 30 s (1 s again after a run of a minute). A launcher whose version is not in the folder SHALL copy itself there and make it `current`. Stopping the launcher SHALL stop the agent; a clean exit of the agent SHALL end the launcher.

#### Scenario: Crash on Windows
- **WHEN** the running version crashes on Windows
- **THEN** the launcher starts it again after 1 second, and after 2 seconds if it crashes again

#### Scenario: First start
- **GIVEN** an empty versions folder
- **WHEN** `dalan start` runs version 1.4.0
- **THEN** `versions/1.4.0/dalan` is a copy of it, `current` says `1.4.0`, and that copy runs
