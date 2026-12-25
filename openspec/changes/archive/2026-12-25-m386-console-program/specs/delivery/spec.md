## MODIFIED Requirements

### Requirement: DEL-10 CI that fits a private repository
`pr-checks` SHALL use only GitHub's Linux x64 machines. Mac, Windows and ARM machines SHALL be used only by the agent release (DEL-15) and by the build of the separate console (DEL-23). Only an agent release SHALL keep its build files (3 days); the tests artifact of `pr-checks` SHALL be deleted when the tests end.

#### Scenario: A pull request that changes code
- **WHEN** `pr-checks` runs for a branch that changes `src/Relay/Dalan.Relay/Bots/BotEndpoints.cs`
- **THEN** the jobs run on Linux, and no Mac, Windows or ARM machine starts

#### Scenario: A pull request of only docs
- **WHEN** `pr-checks` runs for a branch that changes only `docs/UI.md` and `openspec/specs/client/spec.md`
- **THEN** only the checks job runs, with the client tests

#### Scenario: A release
- **WHEN** the agent release runs
- **THEN** the agent is built on Mac, Windows and ARM machines, and `pr-checks` never starts one

#### Scenario: The tests file
- **WHEN** the test jobs end, passed or failed
- **THEN** the run's `tests` artifact is deleted

### Requirement: DEL-14 Checks by changed area
`pr-checks` SHALL run only the parts the branch changes against main: Web (`client/`, `ui/`, `tests/client-e2e/`, `VERSION`), Server (`src/`, .NET tests and build files), Agent (`agent/`, `tests/console/`, `tests/contract/`, and `src/Sites/` too: DEL-22), and always Specs and scripts. Docs, scripts and other workflows add no part; any other file SHALL run every part. A change of a .NET test project with no other part SHALL run only that project's group (Relay also runs Telegram's).

#### Scenario: Only the client
- **WHEN** `pr-checks` runs for a branch that changes only `client/src/pages/not-found.ts`
- **THEN** the client checks and tests, the browser tests and `Dalan.Host.Tests` (the server embeds the client) run with the always part, no agent is built, and `result` passes when they pass

#### Scenario: The server
- **WHEN** the branch changes `src/Relay/Dalan.Relay/Bots/BotEndpoints.cs`
- **THEN** every .NET test project, the release smoke test, the browser tests and the Docker image run, and no agent is built

#### Scenario: Only the agent
- **WHEN** the branch changes only `agent/Dalan.Agent/Updater.cs`
- **THEN** the agent is built and its console tests run, only the .NET tests of the agent, the console and the architecture run (`Dalan.Sites.Tests`, `Dalan.Console.Tests`, `Dalan.Architecture.Tests`), and the browser tests do not run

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

### Requirement: DEL-22 The contract test
`tests/contract/console_contract.sh <dalan> <console>` SHALL test the contract between the two programs from outside, with no code of either. It SHALL start by itself in `pr-checks` for a change of the agent or the sites service, with the console inside `dalan` and with the separate one (CON-470), and in the agent release on every system whose file runs there, before that file is published.

#### Scenario: The five checks
- **WHEN** the test runs
- **THEN** it passes only when (1) `prepare` gives the port, `ready` comes and the page opens through the tunnel after the passkey, (2) the same request straight to the port with no proof, with no `X-Dalan-Auth-Time` or for another host gets 401, (3) after SIGKILL of `dalan` the port is free within 10 seconds and no console is left, (4) the proof is in no output, log, command line or environment, and (5) the console's messages that the site's guide quotes are in the console's file

#### Scenario: A console that opens without the passkey time
- **WHEN** a pull request makes the console answer a request with no `X-Dalan-Auth-Time`
- **THEN** `pr-checks` fails

#### Scenario: Windows
- **WHEN** the agent release builds `dalan-windows-x64.exe` and the contract test fails on it
- **THEN** no file of that release reaches the server

## ADDED Requirements

### Requirement: DEL-23 The separate console in CI
For a change of the Agent part `pr-checks` SHALL build the program `console` (CON-470) with Native AOT for linux-x64 and run the contract test and all of `tests/console` with it, on its own machine. `console-build` SHALL start by itself for a pull request that changes the console or the contract; it SHALL build `console` for every system of `.github/agent-systems.json` and run the contract test on each one whose file runs there. It SHALL read no secret and keep no file.

#### Scenario: A change that only the separate console breaks
- **WHEN** a pull request makes `console` answer another way than `dalan console`
- **THEN** its job in `pr-checks` fails, and so does **Result**

### Requirement: DEL-24 The console's code is frozen
`pr-checks` SHALL fail for a pull request that changes the console's code in this repository (`agent/Dalan.Agent/Console/`, `agent/Dalan.Console/`, `tests/console/`; not their `.md` files), before any part is built, and SHALL name the files and the way to lift the freeze. A line `Console-Unfreeze: <why>` in a commit message of the pull request SHALL lift it for that pull request only.

#### Scenario: A usual change
- **WHEN** a pull request changes `agent/Dalan.Agent/Console/Chat.cs`
- **THEN** `pr-checks` fails and names the file, and `scripts/pr-merge.sh` does not merge it

#### Scenario: An urgent fix
- **WHEN** a commit of that pull request has the line `Console-Unfreeze: the terminal does not open`
- **THEN** the check passes, shows the reason, and asks for the same fix in the console's own repository

#### Scenario: The next pull request
- **WHEN** that fix is merged and another pull request changes the console with no such line
- **THEN** `pr-checks` fails
