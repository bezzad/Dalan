## ADDED Requirements

### Requirement: CLI-130 Errors say what failed
A failed call SHALL talk about the connection only when the server did not answer. An answer with an error code the page does not know SHALL say that the server could not do it. `backup_not_ready` SHALL tell the admin to run `install.sh` again (ADM-21).

#### Scenario: The server answered
- **WHEN** a call gets 500 with no code, or a code the page does not know
- **THEN** the message says the server could not do it, not "check your connection"

#### Scenario: Backup folder missing
- **WHEN** Back up now gets 503 `backup_not_ready`
- **THEN** the message says to run `deploy/install.sh` again
