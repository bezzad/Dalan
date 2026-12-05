## MODIFIED Requirements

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

## ADDED Requirements

### Requirement: DEL-19 Automation first
No routine CI/CD step SHALL need the owner: the checks of a pull request (DEL-01), the site deploy (OPS-16), the agent release (DEL-15) and the server setup (OPS-21) SHALL start by themselves. "Run workflow" MAY stay on a workflow for recovery and SHALL never be needed in normal work. Only `server-move` (OPS-24), which needs a new server's address, SHALL run by hand. No instruction for agents or the owner SHALL ask for a manual run of `pr-checks`.

#### Scenario: A new workflow runs only by hand
- **WHEN** a routine workflow has no automatic trigger
- **THEN** the workflow test fails

#### Scenario: A doc asks for a manual check run
- **WHEN** `CLAUDE.md`, `AGENTS.md` or a doc says to start `pr-checks` by hand
- **THEN** the workflow test fails
