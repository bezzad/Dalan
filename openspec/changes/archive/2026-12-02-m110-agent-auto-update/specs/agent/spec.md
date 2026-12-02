## ADDED Requirements

### Requirement: AGT-26 Automatic update
Under the launcher, on `update` from the server (SITE-43) or on 426 `update_required`, the agent SHALL download `manifest.json`, `manifest.sig` and its own file from `/downloads`, check the signature with the public key inside it and the file's SHA-256, and switch only when no request came for `idle_seconds`. A wrong signature or hash SHALL never be kept. `dalan update` SHALL do the same at once, print each step and make the new version current.

#### Scenario: Wrong signature
- **WHEN** the downloaded manifest's signature is wrong
- **THEN** nothing is kept, the old version keeps running, and the agent prints why

#### Scenario: Idle
- **GIVEN** a checked download of a newer version
- **WHEN** no visitor request came for `idle_seconds`
- **THEN** the agent names the version for the launcher and exits with code 75

### Requirement: AGT-30 Rollback after a bad update
After a switch, a version that does not open its tunnel within `health_seconds` SHALL be stopped and replaced by the one before, and the launcher (AGT-25) SHALL print the rollback.

#### Scenario: Bad update
- **GIVEN** version 2 exits at once after start
- **WHEN** the launcher switches from version 1 to version 2
- **THEN** it goes back to version 1 and runs it again
