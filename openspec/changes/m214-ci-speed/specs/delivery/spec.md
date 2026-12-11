## MODIFIED Requirements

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

## ADDED Requirements

### Requirement: DEL-20 Fast checks
`pr-checks` SHALL build the agent and run its console tests on their own machine, next to the build and the tests, so
nothing waits for them. The build and agent jobs SHALL restore NuGet packages from a cache keyed on the package list;
the browser tests SHALL take npm packages and the Playwright browser from a cache.

#### Scenario: Only the agent
- **WHEN** the branch changes only `agent/Dalan.Agent/Updater.cs`
- **THEN** the agent job and the build start together, and `Dalan.Sites.Tests` starts when the build ends

#### Scenario: A second run
- **WHEN** a pull request gets a new commit that changes no package
- **THEN** NuGet packages, npm packages and the browser come from the cache
