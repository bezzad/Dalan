## MODIFIED Requirements

### Requirement: OPS-29 No site build for an agent-only merge
If only `agent/`, `.github/`, `openspec/`, `docs/` or `tests/` changed since the running release, the server SHALL record `pull-skipped` and skip build and deploy. Exceptions are `docs/UI.md`, `docs/PAGES.md` and both build smoke scripts in `tests/delivery/`. These inputs, paths outside the list and unknown bases SHALL trigger a site build with full history (OPS-17). The agent release SHALL wait for the build lock as long as `deploy/agent-deploy.sh` allows (DEL-15).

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
