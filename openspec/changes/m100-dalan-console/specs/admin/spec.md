## ADDED Requirements

### Requirement: Beta and stable channels (ADM-32)
A user in `Agent:BetaUsers` SHALL get new versions in channel `beta`; everyone else `stable`. An admin SHALL promote a version to stable only when beta has at least `Agent:StableMinReports` successes and no failure, rollback or blocked report.

#### Scenario: Not ready
- **GIVEN** a version with one rollback in beta
- **WHEN** an admin tries to promote it
- **THEN** the promote is refused and says why
