## ADDED Requirements

### Requirement: ADM-32 Beta and public versions
A user who turned on beta SHALL be in channel `beta` and be offered every release; anyone else SHALL be in `stable` and be offered a release only after an admin made it public. The session answer SHALL say the channel. A halted version (ADM-31) SHALL not be offered to either.

#### Scenario: Beta first
- **GIVEN** release 1.130.0 that is not public, and Sara with beta on
- **WHEN** Sara's agent and Ali's agent open a session
- **THEN** only Sara's gets `update`, and after an admin makes 1.130.0 public, Ali's gets it too
