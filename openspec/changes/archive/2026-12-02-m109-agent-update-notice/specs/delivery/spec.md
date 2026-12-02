## ADDED Requirements

### Requirement: DEL-13 The agent has the release's version
A release run (DEL-10) SHALL build every agent file with the version of the release commit (OPS-17, without the `v`), and `dalan version` SHALL print it, so versions compare. A build outside a release keeps the version in the project file.

#### Scenario: Release
- **GIVEN** the release commit is v1.250.0
- **WHEN** the agent files are built
- **THEN** `dalan version` prints `dalan 1.250.0` and the manifest's version is 1.250.0
