## MODIFIED Requirements

### Requirement: DEL-09 Installs take nothing from a foreign host
`install.sh`, `install.ps1` and `dalan.mjs` (the files a user runs) SHALL name no host except the Dalan address given to them (`__DALAN_URL__`, `DALAN_URL`): no GitHub, npm, NuGet, CDN or any other address. The agent SHALL have no default server except `dalanet.ir`. It SHALL download from one other place only: the console from its signed releases on GitHub, and only for a user who has a console and with the switch on (AGT-42, AGT-45). The server's own setup (`deploy/install.sh`) MAY reach foreign hosts once, and the milestone summary SHALL list them.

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

## ADDED Requirements

### Requirement: DEL-27 The bridge test
`tests/contract/bridge.sh` SHALL go, from outside and with a temporary home, from `dalan` 2.217.0 over the `dalan` of the pull request to the newest released console, and test the way back, a refused release and the switch off. `bridge-test` SHALL start by itself for a pull request that changes the agent's own code or this test, on every system of `.github/agent-systems.json` whose file runs there. It SHALL read no secret and keep no build file.

#### Scenario: A pull request loses the accounts
- **WHEN** a pull request makes the outside console start with another settings folder
- **THEN** `bridge-test` fails on every system
