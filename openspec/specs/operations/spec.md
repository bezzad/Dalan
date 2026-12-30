# operations Specification

## Purpose
Defines how the running Dalan server reports its health, starts, stops, logs and reads settings, so it can run under systemd or any container platform.

## Requirements

### Requirement: OPS-01 Liveness endpoint
The server SHALL answer `GET /health` with HTTP 200 and a JSON body with `status` set to `ok` and `version` set to the release version. It MUST NOT call the database or any other dependency.

#### Scenario: Server is running
- **WHEN** a client calls `GET /health`
- **THEN** the response is 200 with JSON `{"status":"ok","version":"<release version>"}`

### Requirement: OPS-02 Readiness endpoint
The server SHALL answer `GET /ready` with HTTP 200 only while it accepts traffic: after its start-up work is done (database schema applied, bot queues reloaded) and before it starts to stop. Otherwise it SHALL answer 503.

#### Scenario: Server is ready
- **WHEN** the server has started and a client calls `GET /ready`
- **THEN** the response is 200

#### Scenario: Server is stopping
- **WHEN** shutdown has started and a client calls `GET /ready`
- **THEN** the response is 503

#### Scenario: Database is not reachable at start
- **GIVEN** the server started and cannot reach the database
- **WHEN** a client calls `GET /ready` and `GET /health`
- **THEN** `/ready` answers 503 and `/health` answers 200

### Requirement: OPS-03 Graceful shutdown
On a stop signal the server SHALL stop taking new connections, let running requests finish, and exit within the configured shutdown timeout (`Dalan:ShutdownTimeoutSeconds`). Long-lived connections (the live stream, a bot long poll, a site tunnel, an agent long poll) and background workers SHALL end at once on the stop signal, so that a server with no other running request exits within `Dalan:StopGraceSeconds` (start 5). A site tunnel SHALL close with WebSocket status 1001.

#### Scenario: Request in flight during stop
- **GIVEN** a request is running
- **WHEN** the server gets a stop signal
- **THEN** the request completes and the server exits within the shutdown timeout

#### Scenario: Long-lived connections do not hold the stop
- **GIVEN** a user has an open live stream, a bot waits in a long poll, and an agent has an open site tunnel
- **WHEN** the server gets a stop signal
- **THEN** the stream ends, the long poll answers, the tunnel closes with status 1001, and the server exits within `Dalan:StopGraceSeconds`

#### Scenario: Deploy gap
- **WHEN** a deploy restarts the server while bots and users are connected
- **THEN** the server refuses connections for at most `Dalan:StopGraceSeconds` plus its start time, not for `Dalan:ShutdownTimeoutSeconds`

### Requirement: OPS-04 Structured logs on stdout
The server SHALL write logs to stdout as one JSON object per line, with time, level, category and message.

#### Scenario: A log line is written
- **WHEN** the server logs a message
- **THEN** stdout gets one line that parses as JSON with `Timestamp`, `LogLevel`, `Category` and `Message`

### Requirement: OPS-05 Settings from files and environment
The server SHALL read settings from its settings file and from environment variables, and an environment variable SHALL win over the file. Secrets MUST NOT be stored in the repository.

#### Scenario: Environment overrides file
- **GIVEN** the settings file sets `Dalan:Version` to `dev`
- **WHEN** the environment variable `Dalan__Version` is `env`
- **THEN** `GET /health` reports version `env`

### Requirement: OPS-06 Probes are private
`/health` and `/ready` SHALL NOT be reachable through the public front proxy; only the server itself and the deploy script on it use them.

#### Scenario: Public call to a probe
- **WHEN** a client on the internet calls `https://<site domain>/health`
- **THEN** the front proxy answers 404 and does not forward the call

### Requirement: OPS-07 Schema is applied at start
At start each service SHALL apply its own database migrations, in its own schema. While the database is not reachable the server SHALL keep running and try again every `Dalan:StartupRetrySeconds` (start 5).

#### Scenario: Empty database
- **WHEN** the server starts on an empty database
- **THEN** the schemas `identity`, `relay` and `admin` exist, each with its own migration history table, and `/ready` answers 200

#### Scenario: Start again
- **WHEN** the server starts on a database that already has the newest schema
- **THEN** it becomes ready and the data is unchanged

### Requirement: OPS-08 No traffic before ready
Until the start-up work is done, every request other than `/health` and `/ready` SHALL get HTTP 503 with error code `not_ready`.

#### Scenario: Call during start-up
- **GIVEN** the server started and cannot reach the database
- **WHEN** a bot calls `GET /v1/updates`
- **THEN** the response is 503 with error code `not_ready`

### Requirement: OPS-14 GitHub login is set up by the install script
With `GITHUB_CLIENT_ID` and `GITHUB_CLIENT_SECRET` in its environment, `deploy/install.sh` SHALL pass them to `setup.sh` in its settings file (mode 600), never on a command line. `setup.sh` SHALL then set `Identity__GitHub__ClientId`, `Identity__GitHub__ClientSecret` and `Identity__GitHub__CallbackUrl` (`https://<site>/api/auth/github/callback`) in `dalan.env`, keep every other line, and restart `dalan` if it runs. Without them `dalan.env` SHALL NOT change.

#### Scenario: New values
- **GIVEN** a server set up before, with a `dalan.env` that has other secrets
- **WHEN** `setup.sh` runs with settings holding id `abc` and secret `s3`
- **THEN** `dalan.env` has `Identity__GitHub__ClientId=abc`, `Identity__GitHub__ClientSecret=s3` and the callback URL of the site, once each, and the other lines are the same

#### Scenario: No values
- **WHEN** `setup.sh` runs with no GitHub settings
- **THEN** `dalan.env` does not change

#### Scenario: Not on the command line
- **WHEN** `install.sh` runs with `GITHUB_CLIENT_SECRET` set
- **THEN** no `ssh` or `scp` command line holds the secret, and the file sent holds it

### Requirement: OPS-16 The server builds main itself
With `PULL_DEPLOY=1`, setup SHALL install the .NET SDK, Node, a read-only GitHub key (port 443, pinned host keys) and `dalan-pull.timer`, every minute. Each run SHALL ask GitHub only for `refs/heads/main`, and build and deploy each new commit once, by the commit's own `deploy/pull-deploy.sh`: `/health` before the switch, `/ready` after it with rollback. A failed build or deploy SHALL keep the running release and its Windows agent file, and SHALL NOT be tried again.

#### Scenario: A changed pull script
- **GIVEN** a commit that changes `deploy/pull-deploy.sh`
- **WHEN** the installed older copy runs
- **THEN** the commit's own copy builds and deploys it

#### Scenario: New main
- **GIVEN** a new commit on main
- **WHEN** the timer runs twice
- **THEN** the commit is built and deployed once, and the Windows agent file stays

#### Scenario: Nothing new
- **GIVEN** main is the running release
- **WHEN** the timer runs
- **THEN** it asks GitHub only for `refs/heads/main` and fetches nothing

#### Scenario: Another branch
- **WHEN** a commit is pushed to a branch other than main
- **THEN** the server never builds it

#### Scenario: Broken build
- **WHEN** the build of the new commit fails
- **THEN** the running release stays, and the next run does not build it again

#### Scenario: GitHub does not answer
- **WHEN** `git ls-remote` fails three times
- **THEN** the run fails, the running release stays, and the next run tries again

#### Scenario: Not ready after the switch
- **WHEN** the deploy of the new commit rolls back
- **THEN** the reason is in the journal, and the next run does not deploy it again

#### Scenario: Two runs at once
- **GIVEN** a run is still building
- **WHEN** the timer starts another run
- **THEN** the second run stops at once and changes nothing

### Requirement: OPS-15 Front proxy for sites and the tunnel
The front proxy SHALL serve the tunnel host (`DALAN_TUNNEL_DOMAIN`, default `tunnel.<site domain>`) like the site domain. Every other HTTPS host SHALL get its certificate on its first visit, only after Dalan says yes (SITE-17), and SHALL go to Dalan with the client's real address and no blocked path. Each `setup.sh` run SHALL write the tunnel host, `Sites__TunnelUrl`, `Sites__Domain` and `Sites__DemoHost` (both `SITES_DOMAIN`; empty: off) into `domains.env`.

#### Scenario: Unknown host
- **WHEN** a client opens `https://shop.<sites domain>` and Dalan has no site `shop`
- **THEN** the proxy asked Dalan and gets no certificate, so the connection fails

#### Scenario: Sites domain from install.sh
- **WHEN** the owner runs `SITES_DOMAIN=dalancloud.ir deploy/install.sh ...`
- **THEN** `domains.env` has `Sites__Domain=dalancloud.ir` and `Sites__DemoHost=dalancloud.ir`, and setup prints the DNS records `dalancloud.ir` and `*.dalancloud.ir`

### Requirement: OPS-09 One-command server setup
`deploy/setup.sh` SHALL prepare a fresh Ubuntu server for the first deploy: the `dalan` and `deploy` users, PostgreSQL with a `dalan` role and database, Caddy and the systemd units. The `deploy` user MAY only restart the `dalan` service with root rights. Running it again SHALL succeed. The server MUST NOT download anything from a foreign host for it.

#### Scenario: Fresh server
- **WHEN** `setup.sh` runs on a fresh server
- **THEN** the `dalan`, `caddy` and backup units are installed and enabled, and Caddy gets the domains

#### Scenario: Server with no swap
- **GIVEN** a server with no swap, of any memory size, and `SWAP_MB` (start 2048) more than 0
- **WHEN** `setup.sh` runs, and runs again
- **THEN** a swap file of `SWAP_MB` is made once and kept after a reboot

#### Scenario: New domains
- **GIVEN** the server was set up for other domains
- **WHEN** `setup.sh` runs with new domains
- **THEN** Caddy and the server's links use the new domains, and `dalan.env` is unchanged

#### Scenario: Deploy user rights
- **WHEN** `setup.sh` is done
- **THEN** the sudoers file lets `deploy` run only `systemctl restart dalan`

### Requirement: OPS-10 Server secrets are made once
`setup.sh` SHALL write `/etc/dalan/dalan.env` (mode 640) with a random database password, a signing key and a push key pair when the file does not exist. It MUST NOT change these secrets later, unless `install.sh` gets `ROTATE_SECRETS=1`. The settings given to `install.sh` SHALL replace their lines on each run. It MAY add the own-mail lines of OPS-13 at the end.

#### Scenario: First run
- **WHEN** `setup.sh` runs on a server without `/etc/dalan/dalan.env`
- **THEN** the file exists with mode 640, a database connection, a signing key and a push key pair

#### Scenario: Second run
- **GIVEN** `/etc/dalan/dalan.env` exists and the owner added the SMS key to it
- **WHEN** `setup.sh` runs again
- **THEN** the file is unchanged and the script succeeds

#### Scenario: Settings from install.sh
- **GIVEN** `/etc/dalan/dalan.env` exists
- **WHEN** `install.sh` runs with `ADMIN_PHONES` and `SMS=log`, and later with `SMS=smsir` and `SMSIR_KEY`
- **THEN** each setting is in the file once, the log sender sends only to `ADMIN_PHONES`, the log sender numbers are removed for SMS.ir, the secrets are unchanged, and an unknown `SMS` value stops the script

#### Scenario: Secrets made again
- **GIVEN** the secrets were seen by someone else
- **WHEN** `install.sh` runs with `ROTATE_SECRETS=1`
- **THEN** the database password, signing key and push keys in `dalan.env` are new, the database role has the new password, and the other settings stay

### Requirement: OPS-11 Daily backup of the server
The server SHALL make one archive `dalan-<UTC date and time>.tar.gz` in `/var/backups/dalan` once a day, mode 640, owner root, group dalan. It SHALL hold the database dump, `dalan.env`, `arvan.env`, `backup.env` (each one that exists), `/var/lib/dalan`, the DKIM key and the wildcard certificate state, and NOT `domains.env`. It SHALL then run `prune.sh` (OPS-25: old archives, uploads and `.dump` files) and write the result to `backup-status`.

#### Scenario: Old dumps
- **GIVEN** an archive and a dump from 20 days ago and an archive from yesterday
- **WHEN** the backup runs with `BACKUP_KEEP_DAYS=14`
- **THEN** a new archive exists with mode 640, yesterday's is kept and the 20-day-old files are deleted

#### Scenario: What is inside
- **WHEN** the backup runs on a server with `dalan.env`, `domains.env`, the "Login with Dalan" key and a chat file
- **THEN** the archive has the dump, `dalan.env`, the key and the chat file, and no `domains.env`

#### Scenario: Dump fails
- **WHEN** `pg_dump` fails
- **THEN** the backup exits with an error, leaves no partial archive, deletes nothing and `backup-status` says it failed

### Requirement: OPS-12 Shutdown drill
`deploy/drill.sh start` SHALL block every new outbound connection from the server except to loopback, private ranges and the ranges in `/etc/dalan/drill-allow.txt`, and SHALL NOT block inbound connections or replies. It SHALL end by itself after `DRILL_MINUTES` (start 60). `drill.sh stop` SHALL remove the block and list each blocked address once.

#### Scenario: Drill on
- **WHEN** the owner runs `drill.sh start` with an allow list
- **THEN** outbound to the listed ranges and private ranges is allowed, other outbound is logged and dropped, replies pass, and a stop is scheduled after `DRILL_MINUTES`

#### Scenario: Drill off
- **GIVEN** the drill blocked calls to two foreign addresses
- **WHEN** the owner runs `drill.sh stop`
- **THEN** the block is removed and the two addresses are printed once each

### Requirement: OPS-13 Own mail for login codes
`setup.sh` SHALL install Postfix that sends only, listens only on loopback and signs mail with DKIM (OpenDKIM, selector `dalan`, key made once). When `dalan.env` has no `Notification__Smtp__Host` line, it SHALL add lines so Dalan sends from `no-reply@<site domain>` through it. It SHALL print the SPF, DKIM and DMARC records for the domain.

#### Scenario: Mail on a new server
- **WHEN** `setup.sh` runs
- **THEN** Postfix listens only on loopback with the site domain as its name, OpenDKIM signs for the site domain, and `dalan.env` sends email by SMTP to `127.0.0.1:25` from `no-reply@<site domain>`

#### Scenario: Server made before own mail
- **GIVEN** a `dalan.env` without an SMTP host
- **WHEN** `setup.sh` runs, and runs again
- **THEN** the mail lines are added once and the old lines stay the same

#### Scenario: Key made once
- **GIVEN** the DKIM key exists
- **WHEN** `setup.sh` runs again
- **THEN** the key is not made again and the same DKIM record is printed

### Requirement: OPS-17 A version that counts up
A release of main (OPS-16) SHALL have `Dalan__Version=v<main>.<major>.<revision>` and `Dalan__Commit=<12-char sha>` in `version.env`; `/health` (private, OPS-06) gives both; the release folder keeps the sha as its name. On the first-parent history of main: `<main>` is the first number in `VERSION` (the owner raises it); a docs-only commit (`openspec/`, `docs/`, `*.md`) SHALL add 1 to `<revision>`; any other commit SHALL add 1 to `<major>` and set `<revision>` to 0.

#### Scenario: A new VERSION
- **GIVEN** the commit of main that sets `VERSION` to a new main, `1`
- **WHEN** the server builds and deploys it
- **THEN** the version is `v1.0.0`, and the release folder is named by the sha

#### Scenario: Every update counts up
- **GIVEN** the server runs `v1.87.2`
- **WHEN** the next commit of main changes code (a feature, a fix, a script or a test)
- **THEN** the version is `v1.88.0`

#### Scenario: A docs update
- **GIVEN** the server runs `v1.88.0`
- **WHEN** the next commit of main changes only `openspec/`, `docs/` or `*.md` files
- **THEN** the version is `v1.88.1`

#### Scenario: Same main
- **WHEN** a commit changes `VERSION` from `1.1` to `1`
- **THEN** main stays `1` and the commit counts as a code update

#### Scenario: Before any VERSION
- **WHEN** a commit older than any `VERSION` is counted
- **THEN** its main is `0`

#### Scenario: Local run
- **WHEN** Dalan runs with no `version.env`
- **THEN** `/health` gives `version` `dev` and `commit` ""

### Requirement: OPS-18 One certificate for every site
With `ARVAN_API_KEY` given to setup, the server SHALL get one Let's Encrypt certificate for `*.<sites domain>` by a DNS challenge at ArvanCloud (lego), check it daily (`dalan-cert.timer`), renew it 30 days before its end, and reload Caddy only when a certificate was made or renewed. The key SHALL be in a file only root reads. Once the certificate exists Caddy SHALL use it for every site host; before that, or with no key, each site gets its own certificate (OPS-15).

#### Scenario: First certificate
- **GIVEN** setup ran with `ARVAN_API_KEY` and `SITES_DOMAIN=dalans.ir`
- **WHEN** the timer runs and lego makes the certificate
- **THEN** Caddy gets the certificate and key, its site block for `*.dalans.ir` uses them, and Caddy reloads once, still running

#### Scenario: Nothing due
- **GIVEN** the certificate has more than 30 days left
- **WHEN** the timer runs
- **THEN** nothing is copied and Caddy does not reload

#### Scenario: No key
- **WHEN** setup runs without `ARVAN_API_KEY`
- **THEN** no timer is enabled and each site gets its own certificate as before

#### Scenario: A new site in a shutdown
- **GIVEN** Caddy has the wildcard certificate
- **WHEN** a visitor opens a site host Caddy never saw
- **THEN** the handshake uses the wildcard certificate and Caddy asks no certificate authority

#### Scenario: Reload without downtime
- **GIVEN** Caddy serves the old wildcard certificate
- **WHEN** the hook gets a new one
- **THEN** the same Caddy process serves the new certificate and no request in between fails (a request cut at the reload
  instant is tried once more at once, as a browser does; one that fails again fails the test with its curl error)
- **AND** Caddy's admin API listens only on a Unix socket that only root and Caddy can open, never on a TCP port

### Requirement: OPS-19 Restore from a backup
`deploy/restore.sh <archive>` SHALL, as root, stop `dalan`, restore the database into a new empty database as the role `dalan` (not the superuser) with the restored `dalan.env` password, put back `dalan.env`, `/var/lib/dalan`, the DKIM key and the certificate state, keep `domains.env`, start `dalan` and write `restore-status`. It SHALL refuse an archive with a link, a special file or no dump, changing nothing, and take from `arvan.env` and `backup.env` only their own setting lines.

#### Scenario: Move to a new server
- **GIVEN** a new server made by `setup.sh`, with its own secrets, and an archive of the old server
- **WHEN** `restore.sh` runs with the archive
- **THEN** `dalan.env`, the "Login with Dalan" key and the chat files are the old server's, the database was restored as role `dalan` with the old password, `domains.env` is the new server's and `dalan` runs

#### Scenario: A bad archive
- **WHEN** the archive holds a link, or `arvan.env` has a line `LD_PRELOAD=/x`
- **THEN** a link refuses the restore and changes nothing; the `LD_PRELOAD` line is not written

### Requirement: OPS-20 Backup and restore on request
`setup.sh` SHALL make `/var/backups/dalan` (root:dalan 750) with `uploads` and `requests` (dalan:dalan 700) and install `restore.sh`, `prune.sh` and the path units. `requests/backup` SHALL start `backup.sh`, `requests/restore` (an archive name) `restore.sh`, `requests/delete-<name>` or a changed `requests/retention` `prune.sh`. Each script SHALL first remove its request. `dalan.service` SHALL write only `uploads` and `requests`; a run that changes it SHALL restart Dalan.

#### Scenario: The dashboard asks for a restore
- **GIVEN** `requests/restore` holds `dalan-upload-2026-11-28-101500.tar.gz`
- **WHEN** `restore.sh --request` runs
- **THEN** the request file is gone and that upload is restored; a name with `/` or `..` is refused

#### Scenario: A new dalan.service
- **GIVEN** setup ran before
- **WHEN** it runs again with a changed `dalan.service`
- **THEN** it restarts Dalan; with the same unit and settings it does not

### Requirement: OPS-22 Visitors wait during a restart
While Dalan is not running or its `/ready` does not answer 200, the front proxy SHALL hold each request (any method) and send it to Dalan as soon as it is ready, for at most `DALAN_UPSTREAM_WAIT` (start `60s`, more than `Dalan:ShutdownTimeoutSeconds`). The proxy SHALL ask `/ready` every second straight on the upstream address, never through a public host, so OPS-06 stays. Only one Dalan process runs at a time.

#### Scenario: Request during a restart
- **GIVEN** Dalan is stopped
- **WHEN** a visitor sends a request and Dalan starts 2 s later
- **THEN** the visitor gets Dalan's 200, not 502 or 503

#### Scenario: Started but not ready
- **GIVEN** Dalan runs and `/ready` answers 503
- **WHEN** a visitor sends a request
- **THEN** Dalan gets no request until `/ready` answers 200, and then the visitor gets 200

### Requirement: OPS-23 The build cannot freeze the server
`dalan-pull.service` SHALL run with `MemoryHigh=2G`, `MemoryMax=2560M`, `MemorySwapMax=0`, `CPUWeight=20` and `OOMScoreAdjust=500`; `dalan.service` SHALL have `OOMScoreAdjust=-500`. `pull-deploy.sh` SHALL build with `MSBUILDDISABLENODEREUSE=1`, `DOTNET_CLI_USE_MSBUILD_SERVER=0` and `UseSharedCompilation=false`, so no build server stays in memory after the build. A build that goes over `MemoryMax` is killed, and the running release stays (OPS-16).

#### Scenario: The units
- **WHEN** setup installs the units with `PULL_DEPLOY=1`
- **THEN** `dalan-pull.service` has the memory cap, `CPUWeight=20` and `OOMScoreAdjust=500`, and `dalan.service` has `OOMScoreAdjust=-500`

#### Scenario: No build servers
- **WHEN** `pull-deploy.sh` runs the build
- **THEN** the build sees `MSBUILDDISABLENODEREUSE=1`, `DOTNET_CLI_USE_MSBUILD_SERVER=0` and `UseSharedCompilation=false`

### Requirement: OPS-21 Server setup from GitHub
Workflow `server-setup` SHALL run `deploy/install.sh` on a GitHub runner after a push to main that changes `deploy/`, `global.json` or a workflow, and by hand, with `SITES_DOMAIN`, `ARVAN_API_KEY`, `PULL_DEPLOY=1` and the deploy user's key read from the server, one run at a time with the deploy by hand. `deploy/ci-ssh.sh` SHALL log in as root to the server in `DEPLOY_HOST` with `SERVER_ROOT_SSH_KEY` and only a host key pinned in `DEPLOY_KNOWN_HOSTS`.

#### Scenario: GitHub cannot reach the server
- **GIVEN** the server does not answer on port 22 from GitHub
- **WHEN** the workflow runs
- **THEN** it fails after three tries with "GitHub cannot reach <server>" and says to run `install.sh` from the owner's computer

#### Scenario: A secret is missing
- **GIVEN** `SERVER_ROOT_SSH_KEY` is empty, or `DEPLOY_KNOWN_HOSTS` has no key for the server
- **WHEN** the workflow runs
- **THEN** it fails at once and names the secret, and nothing reaches the server

#### Scenario: The key is refused or the host key differs
- **GIVEN** the server refuses the key, or answers with another host key
- **WHEN** the workflow runs
- **THEN** it fails and says where the public key goes, or to put the new `ssh-keyscan` output in `DEPLOY_KNOWN_HOSTS`

### Requirement: OPS-24 Move to a new server from GitHub
Workflow `server-move` SHALL run only by hand, one run at a time with the deploy, with the new server's IPv4 address and one step: `prepare`, `cutover`, `install`, `dns`, `finish` or `status` (`deploy/move.sh`; `status` shows the new server's release, build log and `/health`). It SHALL log in as root to the old server (in `DEPLOY_HOST`) and the new one with `SERVER_ROOT_SSH_KEY` and only host keys pinned in `DEPLOY_KNOWN_HOSTS`. `cutover` SHALL first copy both signed agent folders (DEL-25).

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

### Requirement: OPS-25 Delete and keep backups
`deploy/prune.sh` SHALL run as root (`dalan-prune.path` and after each backup). It SHALL remove each `requests/delete-<name>` and delete that archive when the name is an archive name and it is a plain file. Then it SHALL keep, in the folder and in `uploads` each, the newest N archives or those of the last D days, as the first line of `requests/retention` says (`count N` or `days D`), else `days BACKUP_KEEP_DAYS` (start 14). The newest archive of the folder SHALL always stay.

#### Scenario: Keep the newest 2
- **GIVEN** three archives in the folder, two uploads, and `requests/retention` is `count 2`
- **WHEN** `prune.sh` runs
- **THEN** the two newest archives and both uploads are kept and the oldest archive is deleted

#### Scenario: Only old archives
- **GIVEN** only archives from 20 and 30 days ago, and `requests/retention` is `days 7`
- **WHEN** `prune.sh` runs
- **THEN** the archive from 20 days ago is kept and the other is deleted

#### Scenario: A delete request
- **GIVEN** `requests/delete-dalan-2026-11-28-070000.tar.gz` and `requests/delete-x`
- **WHEN** `prune.sh` runs
- **THEN** both request files are gone, that archive is deleted and nothing else is

#### Scenario: A bad retention file
- **GIVEN** `requests/retention` is a link, or holds `count 0` or `days 5; rm -rf /`
- **WHEN** `prune.sh` runs with `BACKUP_KEEP_DAYS=14`
- **THEN** it keeps the archives of the last 14 days

### Requirement: OPS-26 Cookie keys survive a restart
The server SHALL keep its Data Protection key ring (passkey sessions, site logins, file view links) under the application name `Dalan` in `Dalan:KeyFolder`, or when that is empty in `$STATE_DIRECTORY/keys` (systemd's `StateDirectory`, `/var/lib/dalan`), made when missing and readable only by the service user, so a restart or a new release keeps the keys with no unit change. With neither, ASP.NET's default place SHALL be used.

#### Scenario: A cookie after a restart
- **GIVEN** a value protected by a server with `Dalan:KeyFolder` set
- **WHEN** a new server process with the same folder, started from another release folder, reads it
- **THEN** it gets the same value back

#### Scenario: Under systemd
- **GIVEN** no `Dalan:KeyFolder` and `STATE_DIRECTORY` set
- **WHEN** a value is protected, and a new process from another release folder reads it
- **THEN** it gets the same value back, and the keys are in `$STATE_DIRECTORY/keys`

### Requirement: OPS-27 Units and tools update themselves
After a deploy that succeeded, `pull-deploy.sh` SHALL copy the commit's `deploy/*.service|timer|path|socket|sh` to `/opt/dalan/staged`, then write `staged/stamp`. `dalan-units.path` (root) SHALL then run `units.sh`: it SHALL install only Dalan's own unit and tool names, only regular files up to 64 KB, only units the server already has, and only when changed; then reload systemd and restart what changed.

#### Scenario: A changed unit
- **GIVEN** a deploy whose `dalan.service` differs from the installed one
- **WHEN** `units.sh` runs
- **THEN** the new file is installed, systemd reloads and dalan restarts; an enabled timer or path that changed restarts

#### Scenario: Nothing changed
- **GIVEN** the same staged files again
- **WHEN** `units.sh` runs
- **THEN** systemctl is not called

#### Scenario: A name outside the list, a link or a new unit
- **GIVEN** `staged/evil.service`, a `dalan.service` that is a link, a file over 64 KB, and a `dalan-cert.timer` the server does not have
- **WHEN** `units.sh` runs
- **THEN** none of them is installed, and the journal names the new unit, which needs `install.sh`

### Requirement: OPS-28 Every deploy path shows the version
Every deploy of the site SHALL give the shown version of OPS-17, worked out by `deploy/version.sh` on the full history of main, as the third argument of `deploy.sh`, so `version.env` holds `v<main>.<major>.<revision>` and the footer (CLI-72) shows it: the server's own build (OPS-16) and the fallback from the owner's computer (DEL-06, its command in `docs/SERVER.md`).

#### Scenario: Server build
- **WHEN** the server builds and deploys main
- **THEN** `deploy.sh` gets the version of the commit (not only its 12 characters), and the footer shows it

#### Scenario: From the owner's computer
- **WHEN** the owner runs the fallback command of `docs/SERVER.md`
- **THEN** it passes `deploy/version.sh` of the commit to `deploy.sh`

### Requirement: OPS-29 No site build for an agent-only merge
If only `agent/`, `.github/`, `openspec/`, `docs/` or `tests/` changed since the running release, the server SHALL record `pull-skipped` and skip build and deploy. Exceptions are `docs/UI.md`, `docs/PAGES.md` and both build smoke scripts in `tests/delivery/`. These inputs, paths outside the list and unknown bases SHALL trigger a site build with full history (OPS-17). The agent release SHALL wait for the build lock as long as `deploy/agent-deploy.sh` allows (DEL-15).

#### Scenario: An agent-only merge
- **GIVEN** the running release is the commit before
- **WHEN** a merge changes only `agent/Dalan.Agent/Updater.cs`
- **THEN** the server does not build or restart the site, and the journal says it skipped the commit

#### Scenario: SDK work with specs, docs and tests
- **WHEN** an agent merge includes its OpenSpec change, guide and tests, followed by a docs-only commit
- **THEN** neither commit builds the site or changes the live version

#### Scenario: Then a site change
- **WHEN** the next merge changes the site
- **THEN** it is built and deployed with everything since the running release, counting skipped commits

#### Scenario: Site inputs and unknown files
- **WHEN** a change includes a site file, a script used by the build, a guide read by client tests or an unknown path
- **THEN** the server builds the site

### Requirement: OPS-30 The server gets the icon converter
`setup.sh` SHALL install Ubuntu's `librsvg2-bin` and the units `dalan-icon.socket` and `dalan-icon@.service`, and enable the socket; running it again SHALL succeed. After that, OPS-27 SHALL keep both current: a changed socket is restarted, and a changed service is used by the next file. Dalan SHALL start and be ready without them. `Relay:IconConverterSocket` SHALL NOT show in the admin settings (ADM-06).

#### Scenario: Setup
- **WHEN** `setup.sh` runs on a fresh server, and runs again
- **THEN** the package is asked for, both units are installed and the socket is enabled

#### Scenario: A changed unit
- **GIVEN** a deploy with a changed `dalan-icon.socket` and `dalan-icon@.service`
- **WHEN** `units.sh` runs
- **THEN** both are installed, systemd reloads, the socket restarts and Dalan does not

#### Scenario: Dalan first
- **GIVEN** a server with no converter
- **WHEN** Dalan starts
- **THEN** `/ready` answers 200

#### Scenario: Hidden setting
- **WHEN** an admin lists the settings
- **THEN** `Relay:MaxButtonIcons` is there with a name, help and range, and `Relay:IconConverterSocket` is not
