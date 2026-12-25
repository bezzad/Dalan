## ADDED Requirements

### Requirement: AGT-40 Two download doors
`/downloads/<file>` (the old door) SHALL serve `Sites:AgentFolder` as AGT-10 says, whatever the v3 door holds. `/downloads/v3/<file>` (the v3 door) SHALL serve the same file names from the folder named like it with `-v3` at the end, on every host of AGT-10 and AGT-29. The v3 door is open when that folder has a `manifest.json`; an open door SHALL serve only its own files. An empty one SHALL answer with the old door's files.

#### Scenario: An installed 2.x
- **GIVEN** the v3 door is open with 3.0.0 and the old door has 2.230.0
- **WHEN** a `dalan` 2.224.0 updates
- **THEN** it gets 2.230.0

#### Scenario: The empty door means up to date
- **GIVEN** the v3 door is empty and the old door has 2.230.0
- **WHEN** a program of version 2.230.0 or 3.0.0 asks `/downloads/v3/` with the strict check of AGT-26
- **THEN** it hears that it is up to date, with no error, and downloads nothing

#### Scenario: A file is missing in the open door
- **GIVEN** the v3 door is open and has no `dalan-macos-x64`
- **WHEN** someone asks for `/downloads/v3/dalan-macos-x64`
- **THEN** the answer is 404, not the old door's file

### Requirement: AGT-41 The install scripts choose the door
`install.sh` and `install.ps1` SHALL download from the old door while the v3 door is empty (AGT-40), with no other step. When it is open they SHALL download from it, but from the old door when the computer has a `dalan` older than 3 or one that does not say its version.

#### Scenario: Install while v3 is empty
- **WHEN** a user runs the one-line install, with or without a `dalan` on the computer
- **THEN** the script makes one download, from `/downloads/`

#### Scenario: Install with v3 open
- **WHEN** a user runs the one-line install on a new computer, and another on a computer with `dalan` 2.224.0
- **THEN** the first downloads from `/downloads/v3/` and the second from `/downloads/`
