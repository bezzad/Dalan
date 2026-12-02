## ADDED Requirements

### Requirement: AGT-27 An update blocked by an antivirus
When the downloaded file is gone at the switch, the launcher SHALL keep the old version and report `blocked`, and `dalan status` SHALL warn that an antivirus may have removed it, until a later update works.

#### Scenario: File removed
- **GIVEN** the new file was downloaded
- **WHEN** it is gone before the switch
- **THEN** the old version runs, `blocked` is reported, and `dalan status` warns

### Requirement: AGT-28 Update reports
After each update try the agent SHALL post `agent_version`, `from_version`, `os`, `arch`, `channel` and `result` (`success`, `failure`, `rollback` or `blocked`) to `/api/agent/reports`, and nothing else: no user, no PC name, no path.

#### Scenario: Success
- **WHEN** an update succeeds
- **THEN** one report with `result` `success` is posted, and its body has only those six fields
