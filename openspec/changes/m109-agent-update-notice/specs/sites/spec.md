## ADDED Requirements

### Requirement: SITE-43 The server tells the agent of a new version
The agent SHALL send its version when it opens a session. When the signed manifest of the server's agent files (DEL-11) names a newer version, the answer SHALL carry `update` with that `version` and `Sites:AgentMinVersion`. An agent older than `Sites:AgentMinVersion`, or with no version while it is set, SHALL get 426 `update_required` and no session. A build of no release (a `+` part) gets neither.

#### Scenario: Newer version
- **GIVEN** the server's manifest names 1.120.0
- **WHEN** an agent of 1.110.0 opens a session
- **THEN** the answer has `update` with `version` 1.120.0, and the agent prints that a new version is out

#### Scenario: Older than the minimum
- **GIVEN** `Sites:AgentMinVersion` is 1.120.0
- **WHEN** an agent of 1.110.0 opens a session
- **THEN** it gets 426 `update_required` and its sites stay offline
