## MODIFIED Requirements

### Requirement: DEL-01 CI gate
The gate SHALL be `scripts/ci.sh` on the owner's computer, with every step of the GitHub workflow `pr-checks`: build, all server and client tests, client type-check, release smoke test, linux-x64 agent, `openspec validate --all --strict`, rule check, script tests, and the Docker image test when Docker is there. It SHALL print PASS or FAIL per step and the total time, and exit non-zero at the first failure or missing tool. `pr-checks` SHALL run only by hand, and only the parts a branch changes (DEL-14).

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

#### Scenario: A push
- **WHEN** a commit is pushed to a branch or a pull request is opened
- **THEN** `pr-checks` does not start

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

### Requirement: DEL-08 The agent for every system ships with the server
The server's `agent` folder (`Sites:AgentFolder`, AGT-10) SHALL hold the agent, built with Native AOT on its own system and CPU: `dalan-linux-x64`, `dalan-linux-arm64` (AGT-18), `dalan-windows-x64.exe`, `dalan-windows-arm64.exe` (DEL-12), `dalan-macos-arm64` and `dalan-macos-x64`, all from one agent release (DEL-15). Before the first signed release, the server's own build SHALL give `dalan-linux-x64`; a build that cannot make a file SHALL keep the one of the running release (OPS-16).

#### Scenario: Deploy
- **WHEN** an agent release ends
- **THEN** the server's agent folder has the six files and their signed manifest

#### Scenario: The server's own build
- **GIVEN** the running release has the signed agent files
- **WHEN** the server builds and deploys a new main
- **THEN** the new release has the same agent files

### Requirement: DEL-10 CI that fits a private repository
`pr-checks` SHALL use only GitHub's Linux x64 machines. Mac, Windows and ARM machines SHALL be used only by the agent release (DEL-15). Only an agent release SHALL keep its build files (3 days); the tests artifact of `pr-checks` SHALL be deleted when the tests end.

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

## ADDED Requirements

### Requirement: DEL-14 Checks by changed area
`pr-checks` SHALL run only the parts the branch changes against main: Web (`client/`, `ui/`, `tests/client-e2e/`, `VERSION`), Server (`src/`, .NET tests and build files), Agent (`agent/`, `tests/console/`), and always Specs and scripts. Docs, scripts and other workflows add no part; any other file SHALL run every part.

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
The last job of `pr-checks`, `result`, SHALL always run, and SHALL fail when a part that ran failed or was cancelled. It is the one check a merge reads.

#### Scenario: A part fails
- **WHEN** the browser tests fail
- **THEN** `result` fails

#### Scenario: Parts skipped
- **WHEN** only docs change and the checks pass
- **THEN** `result` passes

### Requirement: DEL-18 The agent release tries a system again
In the agent release, a system whose job fails or gets no machine SHALL be built once more in the same run (macOS on its fallback image). The files SHALL reach the server only when all six are there.

#### Scenario: No Mac machine comes
- **GIVEN** the macOS arm64 job is cancelled without a machine
- **WHEN** the first round ends
- **THEN** it is built again on the fallback macOS image, and the release goes on when that passes

#### Scenario: A file is missing
- **WHEN** a system fails twice
- **THEN** nothing reaches the server and the run fails
