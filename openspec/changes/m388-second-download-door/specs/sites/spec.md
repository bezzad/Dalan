## ADDED Requirements

### Requirement: SITE-77 An agent is offered the release of its own door
The update notice of SITE-43 SHALL name the release of the v3 door (AGT-40) for an agent of version 3 or higher, and the release of the old door for any other.

#### Scenario: Two agents
- **GIVEN** the old door has 2.230.0 and the v3 door 3.1.0
- **WHEN** an agent 2.224.0 and an agent 3.0.0 connect
- **THEN** the first is offered 2.230.0 and the second 3.1.0

#### Scenario: The empty door
- **GIVEN** the old door has 2.230.0 and the v3 door is empty
- **WHEN** an agent 3.0.0 connects
- **THEN** it is offered nothing
