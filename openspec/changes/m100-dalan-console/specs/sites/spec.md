## ADDED Requirements

### Requirement: The server tells the agent of a new version (SITE-43)
When a new agent version is out for an agent's channel (ADM-32), the server SHALL send `{"type":"update","version","min_version"}` on its open session. A session opened by an agent older than `Agent:MinVersion` SHALL get `update_required` instead of `session_opened`.

#### Scenario: Older than the minimum
- **GIVEN** `Agent:MinVersion` is 1.120.0
- **WHEN** an agent of 1.110.0 opens a session
- **THEN** it gets `update_required` and its sites stay offline
