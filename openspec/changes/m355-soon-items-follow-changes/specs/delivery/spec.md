## MODIFIED Requirements

### Requirement: DEL-02 Every rule has a test
CI SHALL fail when a rule ID in a requirement name in `openspec/specs` or in an active change has no test that names that ID. Server tests are under `tests/`, client tests under `client/tests/`. An active change whose `proposal.md` has the line `Status: plan only` is not built yet: the check SHALL skip its rules and print its name. In the archive or in `openspec/specs` its rules SHALL need tests.

#### Scenario: Rule without a test
- **GIVEN** a spec has requirement `OPS-99 Something`
- **WHEN** no file under `tests/` or `client/tests/` contains `OPS-99`
- **THEN** the rule check fails and names `OPS-99`

#### Scenario: A plan
- **GIVEN** an active change with the line `Status: plan only` and a new rule with no test
- **WHEN** the rule check runs
- **THEN** it passes and names the plan; without that line, or when the rule is in `openspec/specs`, it fails

### Requirement: DEL-14 Checks by changed area
`pr-checks` SHALL run only the parts the branch changes against main: Web (`client/`, `ui/`, `tests/client-e2e/`, `VERSION`), Server (`src/`, .NET tests and build files), Agent (`agent/`, `tests/console/`), and always Specs and scripts. Docs, scripts and other workflows add no part; any other file SHALL run every part. A change of a .NET test project with no other part SHALL run only that project's group (Relay's test app also runs the Telegram tests).

#### Scenario: Only the client
- **WHEN** `pr-checks` runs for a branch that changes only `client/src/pages/not-found.ts`
- **THEN** the client checks and tests, the browser tests and `Dalan.Host.Tests` (the server embeds the client) run with the always part, no agent is built, and `result` passes when they pass

#### Scenario: The server
- **WHEN** the branch changes `src/Relay/Dalan.Relay/Bots/BotEndpoints.cs`
- **THEN** every .NET test project, the release smoke test, the browser tests and the Docker image run, and no agent is built

#### Scenario: Only the agent
- **WHEN** the branch changes only `agent/Dalan.Agent/Updater.cs`
- **THEN** the agent is built and its console tests run, `Dalan.Sites.Tests` is the only .NET test, and the browser tests do not run

#### Scenario: Only docs
- **WHEN** the branch changes only `docs/UI.md` and `openspec/specs/client/spec.md`
- **THEN** only the always part runs, with the client tests

#### Scenario: An unknown file
- **WHEN** the branch changes `nuget.config`
- **THEN** every part runs

#### Scenario: Only scripts
- **WHEN** the branch changes only `deploy/deploy.sh` and `tests/deploy/deploy_test.sh`
- **THEN** only the always part runs

#### Scenario: Only a test project
- **WHEN** the branch changes only `tests/Dalan.Identity.Tests/SessionTests.cs`
- **THEN** the build and only `Dalan.Identity.Tests` run with the always part; no agent, browser tests or Docker image

#### Scenario: Only an archived change
- **WHEN** the branch only moves a folder of `openspec/changes` to its archive
- **THEN** the always part runs the client tests, so a landing item that still says "soon" fails (CLI-37)
