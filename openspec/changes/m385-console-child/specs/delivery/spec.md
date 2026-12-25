## ADDED Requirements

### Requirement: DEL-22 The contract test
`tests/contract/console_contract.sh <dalan> <console>` SHALL test the contract between the two programs from outside, with no code of either. It SHALL start by itself in `pr-checks` for a change of the agent or the sites service, and in the agent release on every system whose file runs there, before that file is published.

#### Scenario: The five checks
- **WHEN** the test runs
- **THEN** it passes only when (1) `prepare` gives the port, `ready` comes and the page opens through the tunnel after the passkey, (2) the same request straight to the port with no proof, with no `X-Dalan-Auth-Time` or for another host gets 401, (3) after SIGKILL of `dalan` the port is free within 10 seconds and no console is left, (4) the proof is in no output, log, command line or environment, and (5) the console's messages that the site's guide quotes are in the console's file

#### Scenario: A console that opens without the passkey time
- **WHEN** a pull request makes the console answer a request with no `X-Dalan-Auth-Time`
- **THEN** `pr-checks` fails

#### Scenario: Windows
- **WHEN** the agent release builds `dalan-windows-x64.exe` and the contract test fails on it
- **THEN** no file of that release reaches the server

## MODIFIED Requirements

### Requirement: DEL-14 Checks by changed area
`pr-checks` SHALL run only the parts the branch changes against main: Web (`client/`, `ui/`, `tests/client-e2e/`, `VERSION`), Server (`src/`, .NET tests and build files), Agent (`agent/`, `tests/console/`, `tests/contract/`, and `src/Sites/` too, for the contract test of DEL-22), and always Specs and scripts. Docs, scripts and other workflows add no part; any other file SHALL run every part. A change of a .NET test project with no other part SHALL run only that project's group (Relay's test app also runs the Telegram tests).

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

#### Scenario: The sites service
- **WHEN** the branch changes only a file under `src/Sites/`
- **THEN** the Server part runs, and the agent is built with its console tests and the contract test
