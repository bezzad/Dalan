## ADDED Requirements

### Requirement: OPS-29 No site build for an agent-only merge
`deploy/pull-deploy.sh` SHALL NOT build or deploy a commit of main whose changes since the running release are only
under `agent/`, `tests/console/` or `.github/`; it SHALL write the commit to `pull-skipped` and not look at it again.
The next commit that changes anything else SHALL be built and deployed as usual. The agent release (DEL-15) SHALL wait
for a running server build as long as `deploy/agent-deploy.sh` waits for its lock.

#### Scenario: An agent-only merge
- **GIVEN** the running release is the commit before
- **WHEN** a merge changes only `agent/Dalan.Agent/Updater.cs`
- **THEN** the server does not build or restart the site, and the journal says it skipped the commit

#### Scenario: Then a site change
- **WHEN** the next merge changes the site
- **THEN** it is built and deployed with everything since the running release
