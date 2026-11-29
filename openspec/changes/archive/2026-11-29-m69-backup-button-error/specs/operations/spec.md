## MODIFIED Requirements

### Requirement: OPS-20 Backup and restore on request
`setup.sh` SHALL make `/var/backups/dalan` (root:dalan 750) with `uploads` and `requests` (dalan:dalan 700), install `restore.sh` and the units `dalan-backup.path` and `dalan-restore.path`. A file `requests/backup` SHALL start the backup; a file `requests/restore` holding an archive name SHALL start `restore.sh` with that archive from `/var/backups/dalan` or `uploads`. Each script SHALL remove its request file first. `dalan.service` SHALL be able to write only `uploads` and `requests` there. A run that changes `dalan.service` SHALL restart Dalan, so it takes effect at once.

#### Scenario: The dashboard asks for a restore
- **GIVEN** `requests/restore` holds `dalan-upload-2026-11-28-101500.tar.gz`
- **WHEN** `restore.sh --request` runs
- **THEN** the request file is gone and that upload is restored; a name with `/` or `..` is refused

#### Scenario: A new dalan.service
- **GIVEN** setup ran before
- **WHEN** it runs again with a changed `dalan.service`
- **THEN** it restarts Dalan; with the same unit and settings it does not
