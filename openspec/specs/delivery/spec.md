# delivery Specification

## Purpose
Defines the gates every change passes and how a release reaches the server, so bad code does not ship and a failed deploy goes back to the last good release by itself.

## Requirements

### Requirement: DEL-01 CI gate
The gate SHALL be `scripts/ci.sh`, with every step of the GitHub workflow `pr-checks` (builds, tests, specs, rule check, script tests; the Docker image test when Docker is there). It SHALL print PASS or FAIL per step and the total time, and exit non-zero at the first failure or missing tool. `pr-checks` SHALL start by itself when a pull request to main is opened, reopened or gets a new commit, run only the changed parts (DEL-14), and cancel the older run of that pull request.

#### Scenario: A test fails
- **WHEN** a test fails during `scripts/ci.sh`
- **THEN** it prints FAIL for that step and exits with a non-zero code

#### Scenario: A tool is missing
- **GIVEN** `caddy` is not on the PATH
- **WHEN** the owner runs `scripts/ci.sh`
- **THEN** it fails at once and names `caddy`

#### Scenario: The two gates drift apart
- **WHEN** a test script or test project is in the workflow and not in `scripts/ci.sh` (or the other way)
- **THEN** the workflow test fails

#### Scenario: A pull request is opened
- **WHEN** a pull request to main is opened or reopened
- **THEN** `pr-checks` starts by itself

#### Scenario: A fix is pushed
- **GIVEN** `pr-checks` of a pull request is running or has failed
- **WHEN** a new commit is pushed to its branch
- **THEN** the old run is cancelled and a new run starts by itself

#### Scenario: A branch with no pull request
- **WHEN** a commit is pushed to a branch with no pull request to main
- **THEN** `pr-checks` does not start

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

### Requirement: DEL-03 Self-contained release
A release SHALL be one self-contained linux-x64 executable, plus its settings file, that runs on a server with no .NET installed.

#### Scenario: Run on a clean machine
- **WHEN** the release file runs on Linux x64 without .NET
- **THEN** the server starts and `GET /health` answers 200

### Requirement: DEL-04 Deploy with automatic rollback
The deploy SHALL copy the release to a new folder, sending only the parts that differ from the current release, point the current link to it, restart the service, and wait for `/ready`. If `/ready` is not 200 within the configured wait, it SHALL point the link back to the previous release, restart, and exit with an error.

#### Scenario: Healthy release
- **WHEN** the new release answers `/ready` with 200 in time
- **THEN** the current link points to the new release and the deploy exits with success

#### Scenario: Broken release
- **WHEN** the new release does not answer `/ready` with 200 in time
- **THEN** the current link points to the previous release, the service is restarted, and the deploy exits with an error

#### Scenario: Only changes are sent
- **GIVEN** the current release has the same `Dalan.Host` (content and time) as the new one and another `appsettings.json`
- **WHEN** the new release is deployed
- **THEN** its `Dalan.Host` is a hard link to the current one, its `appsettings.json` is the new file, and the current release is not changed

### Requirement: DEL-05 Keep recent releases
After a successful deploy, the server SHALL keep the configured number of newest releases and delete older ones. The current release MUST NOT be deleted.

#### Scenario: More releases than the limit
- **GIVEN** the keep count is 5 and the server has 7 releases
- **WHEN** a deploy succeeds
- **THEN** the 5 newest releases remain, including the current one

### Requirement: DEL-06 How a release reaches the server
The deploy script SHALL deploy a release folder it is given, and SHALL NOT itself reach GitHub or any foreign host. The way a release of the site reaches the server SHALL be the server's own build of main (OPS-16), which reaches only GitHub; the fallback SHALL be `deploy.sh` from the owner's computer over SSH. No GitHub workflow SHALL deploy the site. A deploy SHALL keep the running release's signed agent files (DEL-11) when the new release has no `agent/manifest.json`.

#### Scenario: Server has no internet
- **GIVEN** the server cannot reach GitHub
- **WHEN** the owner's computer deploys over SSH
- **THEN** the deploy succeeds using only the SSH connection

#### Scenario: A merge to main
- **WHEN** a pull request is merged to main
- **THEN** GitHub CI does not deploy the site; the server builds the new main itself

#### Scenario: Signed agent files stay
- **GIVEN** the running release has `agent/manifest.json`
- **WHEN** a release built on the owner's computer (no manifest) is deployed
- **THEN** the new release has the running release's agent files and manifest

### Requirement: DEL-07 One SSH connection, tried again
The deploy SHALL open one SSH connection to the server, trying up to `SSH_TRIES` times (start 5) with `SSH_TIMEOUT` seconds each (start 30), and send every command and upload over that connection. If no try connects, it SHALL exit with an error and change nothing on the server.

#### Scenario: The link stalls twice
- **GIVEN** the first two SSH tries get no answer
- **WHEN** CI runs the deploy
- **THEN** the third try connects, every later call reuses it, and the deploy succeeds

#### Scenario: No connection
- **GIVEN** no SSH try connects
- **WHEN** CI runs the deploy
- **THEN** the deploy exits with an error and the current link is not changed

### Requirement: DEL-08 The agent for every system ships with the server
The server's `agent` folder (`Sites:AgentFolder`, AGT-10) SHALL hold the agent, built with Native AOT on its own system and CPU (but macOS arm64, DEL-21): `dalan-linux-x64`, `dalan-linux-arm64` (AGT-18), `dalan-windows-x64.exe`, `dalan-windows-arm64.exe` (DEL-12), `dalan-macos-arm64` and `dalan-macos-x64`, all from one agent release (DEL-15). Before the first signed release, the server's own build SHALL give `dalan-linux-x64`; a build with no file SHALL keep the running release's (OPS-16).

#### Scenario: Deploy
- **WHEN** an agent release ends
- **THEN** the server's agent folder has the six files and their signed manifest

#### Scenario: The server's own build
- **GIVEN** the running release has the signed agent files
- **WHEN** the server builds and deploys a new main
- **THEN** the new release has the same agent files

### Requirement: DEL-09 Installs take nothing from a foreign host
`install.sh`, `install.ps1` and `dalan.mjs` (the files a user runs) SHALL name no host except the Dalan address given to them (`__DALAN_URL__`, `DALAN_URL`). The agent SHALL have no default server except `dalanet.ir`. It SHALL download from one other place only: the console's signed releases on GitHub, for a user with a console and the switch on (AGT-42, AGT-45). The server's own setup (`deploy/install.sh`) MAY reach foreign hosts once, and the milestone summary SHALL list them.

#### Scenario: User scripts
- **WHEN** the three files are scanned for `http://` and `https://` addresses
- **THEN** none is found except the `__DALAN_URL__` placeholder

### Requirement: DEL-10 CI that fits a private repository
`pr-checks` SHALL use only GitHub's Linux x64 machines. Mac, Windows and ARM machines SHALL be used only by the agent release (DEL-15), by the build of the separate console (DEL-23) and by the bridge test (DEL-27). Only an agent release SHALL keep its build files (3 days); the tests artifact of `pr-checks` SHALL be deleted when the tests end.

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

### Requirement: DEL-12 The agent for Windows on ARM
A release run (DEL-10) SHALL also build `dalan-windows-arm64.exe` with Native AOT on a Windows ARM64 runner, the server SHALL offer it (AGT-10), and `install.ps1` SHALL take it on an ARM64 Windows and `dalan-windows-x64.exe` on any other.

#### Scenario: Windows ARM
- **WHEN** a release is built
- **THEN** its `agent` folder has `dalan-windows-arm64.exe`, and `install.ps1` on a Windows ARM64 PC downloads it

### Requirement: DEL-11 A signed release manifest
The agent release (DEL-15) SHALL write `agent/manifest.json` (the agent's version and the SHA-256 of each agent file) and `agent/manifest.sig`, an ECDSA P-256 signature of it made with the repository secret `AGENT_SIGNING_KEY`, which never reaches the server; a release with no key SHALL stop. The agent SHALL hold the public key and accept only a manifest that it verifies. A server build (OPS-16) SHALL keep the signed files of the running release.

#### Scenario: Release
- **WHEN** an agent release is built
- **THEN** the signature of `manifest.json` checks with the agent's public key, and each hash matches its file

#### Scenario: Changed file
- **GIVEN** a signed manifest
- **WHEN** one byte of the manifest is changed
- **THEN** the agent does not accept it

#### Scenario: Server build
- **GIVEN** a running release with a signed manifest
- **WHEN** the server builds a new main
- **THEN** the new release has the same signed agent files and manifest, not its own build of the Linux agent

### Requirement: DEL-13 The agent has the release's version
The agent release (DEL-15) SHALL build every agent file with the agent's version (DEL-16), and `dalan version` SHALL print it, so versions compare. A build outside the agent release keeps the version in the project file.

#### Scenario: Release
- **GIVEN** the agent's version at the release commit is 2.7.0
- **WHEN** the agent files are built
- **THEN** `dalan version` prints `dalan 2.7.0` and the manifest's version is 2.7.0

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

### Requirement: DEL-15 The agent release
Workflow `agent-release` SHALL start when a push to main changes a non-`.md` file under `agent/` (or the workflow), and by hand. It SHALL build the six agent files of DEL-08 with the agent's version (DEL-16), each on its own system, sign them (DEL-11), put them in the server's agent folder by `deploy/agent-deploy.sh`, and tag the commit `agent-v<version>`. It SHALL NOT build or deploy the site.

#### Scenario: A merge that changes the agent
- **WHEN** a pull request that changes `agent/Dalan.Agent/Updater.cs` is merged
- **THEN** `agent-release` starts, and after it the server's `/downloads/manifest.json` names the new version

#### Scenario: A merge of only the site
- **WHEN** a pull request that changes only `client/` is merged
- **THEN** `agent-release` does not start

#### Scenario: Agent folder on the server
- **GIVEN** the server runs a release with an agent folder
- **WHEN** `deploy/agent-deploy.sh` sends new signed files
- **THEN** the current release's agent folder holds exactly the new files, it waits while the server builds (`pull.lock`), and the site is not restarted

### Requirement: DEL-16 The agent's own version
`agent/VERSION` SHALL hold the agent's major number (start 2; the owner raises it). The agent's version at a commit of main SHALL be `<major>.<n>.0`, `<n>` being the first-parent commits of main since `agent/VERSION` last changed that change a file under `agent/` that is not `.md`. `deploy/version.sh <checkout> <commit> agent` SHALL give it as `v<major>.<n>.0`; the site's version (OPS-17) SHALL NOT change.

#### Scenario: A site commit
- **GIVEN** the agent's version is 2.3.0
- **WHEN** a commit that changes only `client/` lands on main
- **THEN** the agent's version stays 2.3.0 and the site's version counts up

#### Scenario: An agent commit
- **GIVEN** the agent's version is 2.3.0
- **WHEN** a commit that changes `agent/Dalan.Agent/Program.cs` lands on main
- **THEN** the agent's version is 2.4.0

#### Scenario: Above the old scheme
- **GIVEN** an agent of 1.142.1 is installed
- **WHEN** the server offers 2.1.0
- **THEN** the agent sees a newer version and updates

### Requirement: DEL-17 One result check
The last job of `pr-checks`, `result`, SHALL always run, and SHALL fail when a part that ran failed or was cancelled. It is the one check a merge reads. A pull request SHALL be merged by `scripts/pr-merge.sh`, which merges only when the latest `pr-checks` run of the pull request's head commit has finished green, and pins the merge to that commit; a failed, cancelled, skipped, missing or unfinished run SHALL stop the merge.

#### Scenario: A part fails
- **WHEN** the browser tests fail
- **THEN** `result` fails

#### Scenario: Parts skipped
- **WHEN** only docs change and the checks pass
- **THEN** `result` passes

#### Scenario: Merge before the checks end
- **GIVEN** `pr-checks` of the head commit is still running, failed, was cancelled or never ran
- **WHEN** `scripts/pr-merge.sh` is run for the pull request
- **THEN** it does not merge and says why

#### Scenario: Merge on green
- **GIVEN** `pr-checks` of the head commit finished green
- **WHEN** `scripts/pr-merge.sh` is run for the pull request
- **THEN** it merges that commit, and not a commit pushed after it

### Requirement: DEL-18 The agent release tries a system again
In the agent release, a system whose job fails or gets no machine SHALL be built once more in the same run (macOS on its fallback image). The files SHALL reach the server only when all six are there.

#### Scenario: No Mac machine comes
- **GIVEN** a macOS job is cancelled without a machine
- **WHEN** the first round ends
- **THEN** it is built again on the fallback macOS image, and the release goes on when that passes

#### Scenario: A file is missing
- **WHEN** a system fails twice
- **THEN** nothing reaches the server and the run fails

### Requirement: DEL-19 Automation first
No routine CI/CD step SHALL need the owner: the checks of a pull request (DEL-01), the site deploy (OPS-16), the agent release (DEL-15) and the server setup (OPS-21) SHALL start by themselves. "Run workflow" MAY stay on a workflow for recovery and SHALL never be needed in normal work. Only `server-move` (OPS-24), which needs a new server's address, SHALL run by hand. No instruction for agents or the owner SHALL ask for a manual run of `pr-checks`.

#### Scenario: A new workflow runs only by hand
- **WHEN** a routine workflow has no automatic trigger
- **THEN** the workflow test fails

#### Scenario: A doc asks for a manual check run
- **WHEN** `CLAUDE.md`, `AGENTS.md` or a doc says to start `pr-checks` by hand
- **THEN** the workflow test fails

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

### Requirement: DEL-21 The macOS arm64 agent is built on an Intel Mac
The agent release SHALL build `dalan-macos-arm64` with Native AOT on an Intel Mac (`macos-26-intel`, fallback
`macos-15-intel`), so no job waits for an arm64 Mac, which GitHub often does not give. The file is not run there; the
smoke test SHALL check that it is an arm64 file.

#### Scenario: No arm64 Mac
- **GIVEN** GitHub has no free arm64 Mac
- **WHEN** an agent release runs
- **THEN** `dalan-macos-arm64` is built on an Intel Mac, its CPU is checked, and the run ends green

#### Scenario: A file for the wrong CPU
- **WHEN** the cross-built file is not an arm64 file
- **THEN** its job fails and nothing reaches the server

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

### Requirement: DEL-25 Each door has its own folder on the server
`deploy/agent-deploy.sh` SHALL put a signed release of version 3 or higher in the running release's `agent-v3` folder and any other in `agent` (AGT-40), and SHALL NOT touch the other one. A manifest with no x.y.z version SHALL stop it. The server's own build (OPS-16) and a release from another computer (DEL-06) SHALL keep both folders, each as DEL-11 says. For the folder selected by `agent/VERSION`, the server SHALL reuse the signed files without building the agent. Before its first signed release, the server SHALL build Linux x64 for that folder (DEL-08). The standalone fallback build (DEL-06) SHALL still build Linux x64.

#### Scenario: A 3.x release
- **WHEN** the agent release sends 3.0.0
- **THEN** `agent-v3` has it, and every file in `agent` is the one before

#### Scenario: A site build
- **GIVEN** the running release has signed files in `agent` and `agent-v3`
- **WHEN** the server builds and deploys a new main
- **THEN** the new release has the same files in both and the server builds no agent

#### Scenario: First release for a door
- **GIVEN** the selected folder has no signed release, even if the other folder has one
- **WHEN** the server builds the site
- **THEN** it builds Linux x64 for the selected folder and keeps the other folder's files

#### Scenario: Fallback build
- **WHEN** another computer builds the release without the server's current folder
- **THEN** it includes a Linux x64 agent for the selected door

### Requirement: DEL-26 The bridge version is kept in a GitHub Release
Workflow `agent-keep` SHALL start by itself after each successful agent release (DEL-15) of this repository's main, with no signing key and no login to the server. When the released commit has the file `agent/BRIDGE`, it SHALL keep the six agent files and their signed manifest, as the site's old door gives them, in the GitHub Release `agent-v<version>`, not marked as the latest, and only when the signature, every hash and the version are right. Else it SHALL keep nothing.

#### Scenario: A normal version
- **WHEN** an agent release of a commit with no `agent/BRIDGE` ends
- **THEN** no GitHub Release is made

#### Scenario: The bridge
- **WHEN** an agent release of a commit with `agent/BRIDGE` ends
- **THEN** the Release `agent-v<version>` has the eight files that the site serves

#### Scenario: A fork
- **WHEN** a pull request from a fork brings a successful run named `agent-release`
- **THEN** none of its code runs in `agent-keep`, and nothing is kept

#### Scenario: A changed file
- **GIVEN** one file from the site does not match the signed manifest
- **WHEN** the workflow runs for the bridge
- **THEN** it fails and keeps nothing

### Requirement: DEL-27 The bridge test
`tests/contract/bridge.sh` SHALL go, from outside and with a temporary home, from `dalan` 2.217.0 over the `dalan` of the pull request to the newest released console, and test the way back, a refused release and the switch off. `bridge-test` SHALL start by itself for a pull request that changes the agent's own code or this test, on every system of `.github/agent-systems.json` whose file runs there. It SHALL read no secret and keep no build file.

#### Scenario: A pull request loses the accounts
- **WHEN** a pull request makes the outside console start with another settings folder
- **THEN** `bridge-test` fails on every system
