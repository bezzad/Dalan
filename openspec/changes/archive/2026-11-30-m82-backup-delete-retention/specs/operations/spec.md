## ADDED Requirements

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

## MODIFIED Requirements

### Requirement: OPS-11 Daily backup of the server
The server SHALL make one archive `dalan-<UTC date and time>.tar.gz` in `/var/backups/dalan` once a day, mode 640, owner root, group dalan. It SHALL hold the database dump, `dalan.env`, `arvan.env`, `backup.env` (each one that exists), `/var/lib/dalan`, the DKIM key and the wildcard certificate state, and NOT `domains.env`. It SHALL then run `prune.sh` (OPS-25), which deletes archives, uploads and old `.dump` files by the retention (start: older than `BACKUP_KEEP_DAYS`, 14), and write the result to `backup-status`.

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

### Requirement: OPS-20 Backup and restore on request
`setup.sh` SHALL make `/var/backups/dalan` (root:dalan 750) with `uploads` and `requests` (dalan:dalan 700) and install `restore.sh`, `prune.sh`, `dalan-backup.path`, `dalan-restore.path` and `dalan-prune.path`. `requests/backup` SHALL start a backup; `requests/restore` with an archive name SHALL start `restore.sh` with that archive (from the folder or `uploads`); `requests/delete-<name>` and a change of `requests/retention` SHALL start `prune.sh` (OPS-25). Each script SHALL first remove its request. `dalan.service` SHALL write only `uploads` and `requests` there; a run that changes it SHALL restart Dalan.

#### Scenario: The dashboard asks for a restore
- **GIVEN** `requests/restore` holds `dalan-upload-2026-11-28-101500.tar.gz`
- **WHEN** `restore.sh --request` runs
- **THEN** the request file is gone and that upload is restored; a name with `/` or `..` is refused

#### Scenario: A new dalan.service
- **GIVEN** setup ran before
- **WHEN** it runs again with a changed `dalan.service`
- **THEN** it restarts Dalan; with the same unit and settings it does not
