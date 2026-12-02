## ADDED Requirements

### Requirement: SITE-44 What the update needs from the server
The server SHALL serve `manifest.json` and `manifest.sig` of its agent folder under `/downloads`, and the `update` answer (SITE-43) SHALL carry `idle_seconds` (`Sites:AgentUpdateIdleSeconds`) and `health_seconds` (`Sites:AgentUpdateHealthSeconds`); the 426 answer carries `health_seconds` too.

#### Scenario: Update answer
- **GIVEN** a newer signed release on the server
- **WHEN** an older agent opens a session
- **THEN** `update` has `idle_seconds` and `health_seconds`, and `/downloads/manifest.json` and `/downloads/manifest.sig` answer 200
