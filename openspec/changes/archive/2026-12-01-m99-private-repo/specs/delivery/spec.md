## MODIFIED Requirements

### Requirement: DEL-01 CI gate
The gate SHALL be `scripts/ci.sh` on the owner's computer, with every step of the GitHub workflow: build, all server and client tests, client type-check, release smoke test, linux-x64 agent, `openspec validate --all --strict`, rule check, script tests, and the Docker image test when Docker is there. It SHALL print PASS or FAIL per step and the total time, and exit non-zero at the first failure or missing tool. The workflow SHALL run only by hand, with the same steps, on Linux; a change of only docs SHALL run only the checks and the client tests (DEL-10).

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
- **WHEN** a commit is pushed or a pull request is opened
- **THEN** no GitHub CI machine starts

### Requirement: DEL-08 The agent for every system ships with the server
Every release SHALL have the agent, built with Native AOT, in its `agent` folder, which is `Sites:AgentFolder` (AGT-10): `dalan-linux-x64` from each build (the server's own build, `scripts/ci.sh` and CI), and `dalan-linux-arm64` (AGT-18), `dalan-windows-x64.exe`, `dalan-macos-arm64` and `dalan-macos-x64` from a release, a CI run started by hand with deploy on (DEL-10; each on its own system and CPU; Native AOT does not cross them). A build that cannot make a file SHALL keep the one of the running release (OPS-16).

#### Scenario: Deploy
- **WHEN** a manual CI run deploys
- **THEN** the new release has `agent/dalan-linux-x64`, `agent/dalan-linux-arm64`, `agent/dalan-windows-x64.exe`, `agent/dalan-macos-arm64` and `agent/dalan-macos-x64`

#### Scenario: The server's own build
- **WHEN** the server builds and deploys a new main
- **THEN** the new release has a new `agent/dalan-linux-x64` and the running release's ARM64, Windows and macOS files

## ADDED Requirements

### Requirement: DEL-10 CI that fits a private repository
A CI run without deploy SHALL use only GitHub's Linux x64 machines; Mac, Windows and ARM agents and the Docker image SHALL be built only with deploy on (a release). A branch that changes only docs (the OPS-17 rule) SHALL run only the checks and the client tests. Only a release SHALL keep release artifacts; the tests artifact SHALL be deleted when the tests end.

#### Scenario: A pull request that changes code
- **WHEN** CI runs by hand for a branch that changes `client/src/app.ts`
- **THEN** build, tests, checks and browser tests run on Linux, and no Mac, Windows or ARM machine starts

#### Scenario: A pull request of only docs
- **WHEN** CI runs by hand for a branch that changes only `docs/UI.md` and `openspec/specs/client/spec.md`
- **THEN** only the checks job runs, with the client tests

#### Scenario: A release
- **WHEN** CI runs by hand with deploy on
- **THEN** every job runs, the agent is built for every system, and the deploy waits for all of them

#### Scenario: The tests file
- **WHEN** the test jobs end, passed or failed
- **THEN** the run's `tests` artifact is deleted
