## ADDED Requirements

### Requirement: Security alerts with a revoke link (NTF-15)
A change of the Dalan password or a Dalan passkey, a login from a new device, and an alert from the agent (`POST /api/agent/alerts` with its access key: console passkey change, new PC, blocked update) SHALL send the owner a push (NTF-06); with no push subscription, an email (NTF-10). A security alert SHALL have a link that ends the sessions it is about. A normal login SHALL send nothing.

#### Scenario: No push
- **GIVEN** an owner with an email and no push subscription
- **WHEN** they change their password
- **THEN** they get an email with a link that ends their other sessions
