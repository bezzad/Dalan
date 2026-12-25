## ADDED Requirements

### Requirement: AGT-40 Two download doors
`/downloads/<file>` (the old door) SHALL serve `Sites:AgentFolder` as AGT-10 says, whatever the v3 door holds. `/downloads/v3/<file>` (the v3 door) SHALL serve the same file names from the folder next to it with `-v3` after its name, on every host of AGT-10 and AGT-29. The v3 door is open when that folder has a `manifest.json`; an open door SHALL serve only its own files. While it is empty it SHALL answer with the old door's files, so a program that asks it finds a signed release that is not newer than the newest one: up to date, never an error.

The server SHALL offer an agent of version 3 or higher the release of the v3 door, and any other agent the release of the old door (SITE-43).

`install.sh` and `install.ps1` SHALL download from the old door while the v3 door is empty, with no other step. When it is open they SHALL download from it, but from the old door when the computer has a `dalan` older than 3 or one that does not say its version.

#### Scenario: An installed 2.x
- **GIVEN** the v3 door is open with 3.0.0 and the old door has 2.230.0
- **WHEN** a `dalan` 2.224.0 updates
- **THEN** it gets 2.230.0, and the server offers it 2.230.0

#### Scenario: The empty door
- **GIVEN** the v3 door is empty and the old door has 2.230.0
- **WHEN** a program of version 2.230.0 or 3.0.0 asks `/downloads/v3/` with the strict check of AGT-26
- **THEN** it hears that it is up to date, and downloads nothing

#### Scenario: A file is missing in the open door
- **GIVEN** the v3 door is open and has no `dalan-macos-x64`
- **WHEN** someone asks for `/downloads/v3/dalan-macos-x64`
- **THEN** the answer is 404, not the old door's file

#### Scenario: Install while v3 is empty
- **WHEN** a user runs the one-line install, with or without a `dalan` on the computer
- **THEN** the script makes one download, from `/downloads/`

#### Scenario: Install with v3 open
- **WHEN** a user runs the one-line install on a new computer, and another on a computer with `dalan` 2.224.0
- **THEN** the first downloads from `/downloads/v3/` and the second from `/downloads/`
