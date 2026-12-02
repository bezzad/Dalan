## ADDED Requirements

### Requirement: AGT-24 A site served inside the agent
The agent SHALL be able to serve a site with a handler in its own process (the console, CON-02), with no local port and nothing listening on the PC. The tunnel, streaming (AGT-12) and the request line (AGT-17) SHALL work as for a forwarded site.

#### Scenario: No port
- **WHEN** the console's site is online
- **THEN** no new listening port is open on the PC, and `GET /` of the site answers from the agent
