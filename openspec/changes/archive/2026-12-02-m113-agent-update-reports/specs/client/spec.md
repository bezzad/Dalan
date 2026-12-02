## ADDED Requirements

### Requirement: CLI-158 Agent updates in the admin overview
The admin overview SHALL list each agent version and channel with its tries, successes, failure rate and state (offered or halted), newest first, and a halted version SHALL have a Start again button (ADM-31).

#### Scenario: A halted version
- **GIVEN** 1.130.0 stable has 20 tries, 18 successes, and is halted
- **WHEN** an admin opens the overview
- **THEN** its row shows 20, 18, 10% and Halted, with Start again
