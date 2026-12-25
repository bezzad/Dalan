## MODIFIED Requirements

### Requirement: OPS-24 Move to a new server from GitHub
Workflow `server-move` SHALL run only by hand, one run at a time with the deploy, with the new server's IPv4 address and one step: `prepare`, `cutover`, `install`, `dns`, `finish` or `status` (`deploy/move.sh`; `status` shows the new server's release, build log and `/health`). It SHALL log in as root to the old server (in `DEPLOY_HOST`) and the new one with `SERVER_ROOT_SSH_KEY` and only host keys pinned in `DEPLOY_KNOWN_HOSTS`. `cutover` SHALL copy the signed agent folders of the running release, `agent` and `agent-v3` (DEL-25), to the new server before it stops the old one.

#### Scenario: Prepare
- **WHEN** the owner runs the workflow with step `prepare`
- **THEN** `install.sh` runs on the new server with the old server's deploy key, the old GitHub key goes there, its first build of main runs, and no service of the old server is touched

#### Scenario: Cutover
- **GIVEN** the new server has a release
- **WHEN** the owner runs step `cutover`
- **THEN** the old server's build timer and Dalan stop before its last backup, that backup is restored on the new server, `install.sh` runs again there and `/ready` answers

#### Scenario: Cutover moves the DNS records
- **GIVEN** `ARVAN_API_KEY` may change the DNS records of the site domain and `SITES_DOMAIN`
- **WHEN** step `cutover` has restored the backup
- **THEN** every A record there that holds the old address gets the new one (CDN off), and `finish` runs; a refused change starts the old server again, and with no A record of the site domain holding the old address the old server is not touched

#### Scenario: Cutover without a release
- **GIVEN** the new server has no release yet
- **WHEN** step `cutover` runs
- **THEN** it fails and says to run `prepare` first, and the old server is not touched

#### Scenario: A failed cutover
- **GIVEN** the restore fails on the new server
- **WHEN** step `cutover` runs
- **THEN** Dalan and the build timer start again on the old server, and the run fails

#### Scenario: Move with the owner's own backup
- **WHEN** the owner runs step `install`, restores his own backup on the new server, then runs step `dns`
- **THEN** `install.sh` runs on the new server with the public key of `DEPLOY_SSH_KEY` and prints the new server's GitHub key, the A records move as in a cutover, and neither step logs in to the old server

#### Scenario: Finish before the DNS moved
- **GIVEN** `dalanet.ir` still points to the old server
- **WHEN** step `finish` runs
- **THEN** it fails and says which record to change

#### Scenario: Finish
- **GIVEN** the site and API domains point to the new server
- **WHEN** step `finish` runs
- **THEN** Caddy restarts there and `https://<site>/` answers (not `/health`, which is 404 from outside, OPS-06)

#### Scenario: Status after the move
- **GIVEN** `DEPLOY_HOST` is already the new server
- **WHEN** the owner runs step `status` or `finish` with that address
- **THEN** the step runs; `prepare`, `cutover`, `install` and `dns` stop and say the move is done

#### Scenario: Cutover takes the signed agent files
- **GIVEN** the old server has signed files in `agent` and `agent-v3`, and the new one only its own build of the Linux agent
- **WHEN** step `cutover` runs
- **THEN** the new server's running release has the same files in both folders, copied before Dalan stops on the old server; when the copy breaks, the run fails, the old server is not stopped and the new server's folders are as before
