## ADDED Requirements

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
