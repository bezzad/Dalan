## ADDED Requirements

### Requirement: OPS-24 Move to a new server from GitHub
Workflow `server-move` SHALL run only by hand, with the new server's IPv4 address and one step, one run at a time with the deploy. It SHALL log in as root to the old server (in `DEPLOY_HOST`) and the new one with `SERVER_ROOT_SSH_KEY` and only host keys pinned in `DEPLOY_KNOWN_HOSTS`. `deploy/move.sh` does the steps:
- `prepare`: `install.sh` on the new server with the old server's deploy key, then the old server's GitHub key there, then the new server's first build of main. The old server keeps running.
- `cutover`: only when the new server has a release. The old server stops its build timer and Dalan, makes a last backup, which is restored on the new server; `install.sh` runs again there and `/ready` must answer. If a step fails after the old server stopped, Dalan and its build timer start there again.
- `finish`: only when the site and API domains point to the new server; Caddy restarts there and `https://<site>/health` must answer.

#### Scenario: Prepare
- **WHEN** the owner runs the workflow with step `prepare`
- **THEN** the new server has Dalan built from main with the old server's keys, and no service of the old server was touched

#### Scenario: Cutover
- **GIVEN** the new server has a release
- **WHEN** the owner runs step `cutover`
- **THEN** Dalan on the old server stops before its last backup, and that backup is restored on the new server before `install.sh` runs again

#### Scenario: A failed cutover
- **GIVEN** the restore fails on the new server
- **WHEN** step `cutover` runs
- **THEN** Dalan and the build timer start again on the old server, and the run fails

#### Scenario: Finish before the DNS moved
- **GIVEN** `dalanet.ir` still points to the old server
- **WHEN** step `finish` runs
- **THEN** it fails and says which record to change
