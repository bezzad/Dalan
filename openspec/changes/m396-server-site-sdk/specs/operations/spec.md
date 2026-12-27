## MODIFIED Requirements

### Requirement: OPS-29 No site build for an agent-only merge
`deploy/pull-deploy.sh` SHALL skip the site build and deploy when all changes since the running release are in
`agent/`, `.github/`, `openspec/`, `docs/` or `tests/`, except for inputs read by the site checks
(`docs/UI.md`, `docs/PAGES.md` and the release and agent smoke scripts in `tests/delivery/`).
It SHALL record the commit in `pull-skipped` and leave the running version alone. Any other path or an unknown
base SHALL build the site. The next site build SHALL include the whole history since the running release (OPS-17).
The agent release (DEL-15) SHALL wait for a running server build as long as `deploy/agent-deploy.sh` waits for its lock.

#### Scenario: An agent-only merge
- **GIVEN** the running release is the commit before
- **WHEN** a merge changes only `agent/Dalan.Agent/Updater.cs`
- **THEN** the server does not build or restart the site, and the journal says it skipped the commit

#### Scenario: SDK work with specs, docs and tests
- **WHEN** an agent merge includes its OpenSpec change, guide and tests, followed by a docs-only commit
- **THEN** neither commit builds the site or changes the live version

#### Scenario: Then a site change
- **WHEN** the next merge changes the site
- **THEN** it is built and deployed with everything since the running release, counting skipped commits

#### Scenario: Site inputs and unknown files
- **WHEN** a change includes a site file, a script used by the build, a guide read by client tests or an unknown path
- **THEN** the server builds the site
