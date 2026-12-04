## ADDED Requirements

### Requirement: AGT-32 No download of a version that already runs
`dalan update` and the automatic update SHALL download only a release larger than the version that runs: the newer of the file's own version and the version named in `current` of the versions folder, compared number by number (1.10.0 is larger than 1.9.0), ignoring a "+" part. For the same or an older release nothing SHALL be downloaded or made current, and the agent SHALL print "Already up to date".

#### Scenario: Same version
- **GIVEN** the launcher runs 1.142.1 and the server's release is 1.142.1
- **WHEN** the user runs `dalan update`, even from an older copy of the file
- **THEN** nothing is downloaded, and it prints "Already up to date"

#### Scenario: Larger version
- **GIVEN** the launcher runs 1.9.0 and the server's release is 1.10.0
- **WHEN** the user runs `dalan update`
- **THEN** 1.10.0 is downloaded, checked and made current
