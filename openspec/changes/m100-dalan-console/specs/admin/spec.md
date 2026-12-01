## ADDED Requirements

### Requirement: Update reports in the admin panel (ADM-30)
`POST /api/agent/reports` (an access key, rate limited) SHALL save the six fields of AGT-28 only. The admin panel SHALL show for each version and channel: tries, successes, and the failure rate (failure, rollback and blocked over all tries).

#### Scenario: Rate
- **GIVEN** 18 successes and 2 rollbacks of 1.130.0 in beta
- **WHEN** an admin opens the agent page
- **THEN** 1.130.0 beta shows 20 tries and a failure rate of 10%

### Requirement: The rollout stops by itself (ADM-31)
When a version has at least `Agent:HaltMinReports` reports and its failure rate is over `Agent:HaltFailurePercent`, the server SHALL stop offering it (no new `update`) and tell the admins. An admin MAY start it again.

#### Scenario: Halt
- **GIVEN** `Agent:HaltMinReports` 20 and `Agent:HaltFailurePercent` 5
- **WHEN** the 20th report of a version makes its rate 10%
- **THEN** no agent gets `update` for it any more

### Requirement: Beta and stable channels (ADM-32)
A user in `Agent:BetaUsers` SHALL get new versions in channel `beta`; everyone else `stable`. An admin SHALL promote a version to stable only when beta has at least `Agent:StableMinReports` successes and no failure, rollback or blocked report.

#### Scenario: Not ready
- **GIVEN** a version with one rollback in beta
- **WHEN** an admin tries to promote it
- **THEN** the promote is refused and says why
