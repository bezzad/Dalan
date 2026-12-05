## ADDED Requirements

### Requirement: AGT-34 Linux boot readiness
On Linux, installing the binary SHALL be separate from initial systemd user service setup. Service installation SHALL refuse root, reuse one unit, and preserve saved configuration. Installation and local service status SHALL report boot readiness only if the unit is active, persistently enabled and linger is confirmed. The general status command SHALL label remote site states as tunnel connectivity.

#### Scenario: Linger is denied or its result cannot be confirmed

- **GIVEN** a normal Linux user with a saved site and a working user manager
- **WHEN** service installation cannot enable or verify linger
- **THEN** it reports boot readiness as incomplete, exits unsuccessfully, and supplies separate recovery and status commands
