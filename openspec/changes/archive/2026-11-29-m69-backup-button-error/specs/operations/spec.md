## MODIFIED Requirements

### Requirement: OPS-20 Backup and restore on request
`setup.sh` SHALL make `/var/backups/dalan` (root:dalan 750) with `uploads` and `requests` (dalan:dalan 700) and install `restore.sh`, `dalan-backup.path` and `dalan-restore.path`. `requests/backup` SHALL start a backup; `requests/restore` with an archive name SHALL start `restore.sh` with that archive (from the folder or `uploads`). Each script SHALL first remove its request. `dalan.service` SHALL write only `uploads` and `requests` there; a run that changes it SHALL restart Dalan.

#### Scenario: The dashboard asks for a restore
- **GIVEN** `requests/restore` holds `dalan-upload-2026-11-28-101500.tar.gz`
- **WHEN** `restore.sh --request` runs
- **THEN** the request file is gone and that upload is restored; a name with `/` or `..` is refused

#### Scenario: A new dalan.service
- **GIVEN** setup ran before
- **WHEN** it runs again with a changed `dalan.service`
- **THEN** it restarts Dalan; with the same unit and settings it does not
