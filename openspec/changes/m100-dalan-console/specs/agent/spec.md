## ADDED Requirements

### Requirement: Rollback after a bad update (AGT-30)
After an update, a version that does not open its tunnel within `Agent:UpdateHealthSeconds` SHALL be replaced by the one before, and the launcher (AGT-25) SHALL report `rollback`.

#### Scenario: Bad update
- **GIVEN** version 2 exits at once after start
- **WHEN** the launcher switches from version 1 to version 2
- **THEN** it goes back to version 1, which opens its tunnel, and reports `rollback`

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
