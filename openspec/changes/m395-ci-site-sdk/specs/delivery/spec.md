## MODIFIED Requirements

### Requirement: DEL-14 Checks by changed area
`pr-checks` SHALL run only the parts the branch changes against main: Web (`client/`, `ui/`, `VERSION`), Server (`src/`), Agent (`agent/`, `tests/console/`, `tests/contract/`), and always Specs and scripts. A change of only the site SHALL NOT start the agent's jobs, and one of only the agent SHALL NOT start the server's. A shared file SHALL run every part that uses it, an unknown file every part. The build SHALL compile only the .NET test projects that run.

#### Scenario: Only the client
- **WHEN** `pr-checks` runs for a branch that changes only `client/src/pages/not-found.ts`
- **THEN** the client checks and tests, the browser tests and `Dalan.Host.Tests` (the server embeds the client) run with the always part, no agent is built or compiled, and `result` passes when they pass

#### Scenario: The server
- **WHEN** the branch changes `src/Relay/Dalan.Relay/Bots/BotEndpoints.cs`
- **THEN** every .NET test project but `Dalan.Console.Tests`, the release smoke test, the browser tests and the Docker image run, and the agent's jobs do not

#### Scenario: The sites service
- **WHEN** the branch changes only a file under `src/Sites/`
- **THEN** only the Server part runs, and `Dalan.Sites.Tests` tests the tunnel with the agent's code against the real server

#### Scenario: Only the agent
- **WHEN** the branch changes only `agent/Dalan.Agent/Updater.cs`
- **THEN** the agent is built and its console tests run, only the .NET tests of the agent, the console and the architecture are compiled and run (`Dalan.Sites.Tests`, `Dalan.Console.Tests`, `Dalan.Architecture.Tests`), and the browser tests, the release smoke test and the Docker image do not run

#### Scenario: The site and the agent
- **WHEN** the branch changes `client/src/a.ts` and `agent/Dalan.Agent/Updater.cs`
- **THEN** the Web and the Agent part both run

#### Scenario: The build files
- **WHEN** the branch changes `global.json` or `Directory.Build.props`
- **THEN** the Server and the Agent part run with every .NET test project

#### Scenario: The design tokens
- **WHEN** the branch changes `ui/tokens.css`
- **THEN** the Web part runs, and `Dalan.Sites.Tests` too: the gate pages embed them

#### Scenario: The checks themselves
- **WHEN** the branch changes `pr-checks.yml` or `scripts/ci-scope.sh`
- **THEN** every part runs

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
- **THEN** the build and only `Dalan.Identity.Tests` run with the always part; no agent, browser tests or Docker image (a change of the Relay tests also runs the Telegram tests)

#### Scenario: Only the console's or the browser's tests
- **WHEN** the branch changes only `tests/contract/console_contract.py`, or only `tests/client-e2e/console.spec.ts`
- **THEN** only the agent's jobs, or only the browser tests, run with the always part

#### Scenario: Only an archived change
- **WHEN** the branch only moves a folder of `openspec/changes` to its archive
- **THEN** the always part runs the client tests, so a landing item that still says "soon" fails (CLI-37)

### Requirement: DEL-22 The contract test
`tests/contract/console_contract.sh <dalan> <console>` SHALL test the contract between the two programs from outside, with no code of either. It SHALL start by itself in `pr-checks` for a change of the agent, with the console inside `dalan` and with the separate one (CON-470), and in the agent release on every system whose file runs there, before that file is published. The always part SHALL check that the messages it looks for are the ones the site's guide quotes.

#### Scenario: The five checks
- **WHEN** the test runs
- **THEN** it passes only when (1) `prepare` gives the port, `ready` comes and the page opens through the tunnel after the passkey, (2) the same request straight to the port with no proof, with no `X-Dalan-Auth-Time` or for another host gets 401, (3) after SIGKILL of `dalan` the port is free within 10 seconds and no console is left, (4) the proof is in no output, log, command line or environment, and (5) the console's messages that the site's guide quotes are in the console's file

#### Scenario: A console that opens without the passkey time
- **WHEN** a pull request makes the console answer a request with no `X-Dalan-Auth-Time`
- **THEN** `pr-checks` fails

#### Scenario: The guide quotes another message
- **WHEN** a pull request changes only a quoted message in `client/src/consoleGuideText.ts`
- **THEN** `pr-checks` fails with no build of the agent

#### Scenario: Windows
- **WHEN** the agent release builds `dalan-windows-x64.exe` and the contract test fails on it
- **THEN** no file of that release reaches the server
