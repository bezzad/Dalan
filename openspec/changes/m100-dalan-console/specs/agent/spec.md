## ADDED Requirements

### Requirement: A site served inside the agent (AGT-24)
The agent SHALL be able to serve a site with a handler in its own process (the console, CON-02), with no local port and nothing listening on the PC. The tunnel, streaming (AGT-12) and the request line (AGT-17) SHALL work as for a forwarded site.

#### Scenario: No port
- **WHEN** the console's site is online
- **THEN** no new listening port is open on the PC, and `GET /` of the site answers from the agent

### Requirement: Launcher and versions (AGT-25)
The installed `dalan` SHALL be a launcher that runs the version named by `current` in the versions folder, and starts it again after a crash with a wait from 1 to 30 seconds, on every system (also Windows, where AGT-14 alone does not restart it). After an update, a version that does not open its tunnel within `Agent:UpdateHealthSeconds` SHALL be replaced by the one before, and the launcher SHALL report `rollback`.

#### Scenario: Bad update
- **GIVEN** version 2 exits at once after start
- **WHEN** the launcher switches from version 1 to version 2
- **THEN** it goes back to version 1, which opens its tunnel, and reports `rollback`

#### Scenario: Crash on Windows
- **WHEN** the running version crashes on Windows
- **THEN** the launcher starts it again

### Requirement: Automatic update (AGT-26)
On `update` from the server (SITE-43) the agent SHALL download the new file and the manifest in the background, check the manifest's signature with the public key inside the agent and the file's SHA-256, and switch only when idle (no console session, no shell, no request for `Agent:UpdateIdleSeconds`). A wrong signature or hash SHALL never be run. `dalan update` SHALL do the same at once and print each step.

#### Scenario: Wrong signature
- **WHEN** the downloaded manifest's signature is wrong
- **THEN** the file is deleted, the old version keeps running, and the agent reports `failure`

### Requirement: An update blocked by an antivirus (AGT-27)
When the new file disappears or cannot be run after download, the agent SHALL keep the old version, report `blocked`, show a warning in `dalan status`, and ask the server to tell the owner (NTF-15).

#### Scenario: File removed
- **GIVEN** the new file was downloaded
- **WHEN** it is gone before the switch
- **THEN** `dalan status` warns that an antivirus may have blocked the update

### Requirement: Update reports (AGT-28)
After each update try the agent SHALL post `agent_version`, `from_version`, `os`, `arch`, `channel` and `result` (`success`, `failure`, `rollback` or `blocked`), and nothing else: no user, no PC name, no path.

#### Scenario: Success
- **WHEN** an update succeeds
- **THEN** one report with `result` `success` is posted, and its body has only those six fields

### Requirement: Install from the sites domain (AGT-29)
`https://<Sites:Domain>/install.sh` and `/install.ps1` SHALL serve the same scripts as AGT-10, downloading from the sites domain, so a first install needs no international internet (DEL-09).

#### Scenario: Install
- **WHEN** a user runs `curl -fsSL https://dalans.ir/install.sh | sh`
- **THEN** the agent is downloaded from `https://dalans.ir/downloads/` and `dalan version` works
