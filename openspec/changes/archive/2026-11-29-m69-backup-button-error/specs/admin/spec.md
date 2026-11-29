## MODIFIED Requirements

### Requirement: ADM-21 Backups for the admin
`GET /api/admin/backups` SHALL list the archives of `Admin:BackupFolder` and its `uploads`, newest first (name, size, time, uploaded), whether a backup or restore waits, and both status files. `POST /api/admin/backups` SHALL write the backup request (202). `GET /api/admin/backups/{name}` SHALL send that archive; any other name SHALL get 404. Each request and download SHALL be in the audit log. If the server cannot write there, a backup, upload or restore SHALL answer 503 `backup_not_ready`.

#### Scenario: Make and download
- **WHEN** the admin posts a backup request, then downloads `dalan-2026-11-28-070000.tar.gz`
- **THEN** the request file exists, the download is the archive's bytes, and the audit log has `backup.start` and `backup.download`

#### Scenario: A path as a name
- **WHEN** the admin asks for `..%2Fdalan.env`
- **THEN** the answer is 404

#### Scenario: A folder the server cannot write
- **GIVEN** `Admin:BackupFolder` is a file, not a folder
- **WHEN** the admin posts a backup request or uploads an archive
- **THEN** each answer is 503 `backup_not_ready` and the audit log has no backup line
