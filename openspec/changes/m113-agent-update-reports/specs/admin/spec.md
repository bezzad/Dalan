## ADDED Requirements

### Requirement: ADM-30 Update reports in the admin panel
`POST /api/agent/reports` (an access key or session of a builder) SHALL save the six fields of AGT-28 only, and tell the owner on `blocked`. The admin overview SHALL show for each version and channel: tries, successes, and the failure rate (failure, rollback and blocked over all tries).

#### Scenario: Rate
- **GIVEN** 18 successes and 2 rollbacks of 1.130.0 in stable
- **WHEN** an admin opens the overview
- **THEN** 1.130.0 stable shows 20 tries and a failure rate of 10%

### Requirement: ADM-31 The rollout stops by itself
When a version has at least `Sites:AgentHaltMinReports` reports and its failure rate is over `Sites:AgentHaltFailurePercent`, the server SHALL stop offering it (no `update`) and tell the admins in their inbox. An admin MAY start it again.

#### Scenario: Halt
- **GIVEN** `Sites:AgentHaltMinReports` 20 and `Sites:AgentHaltFailurePercent` 5
- **WHEN** the 20th report of a version makes its rate 10%
- **THEN** no agent gets `update` for it any more, until an admin starts it again
