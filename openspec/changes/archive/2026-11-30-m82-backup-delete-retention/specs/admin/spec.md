## ADDED Requirements

### Requirement: ADM-28 Delete a backup
`DELETE /api/admin/backups/{name}` SHALL write the empty file `requests/delete-<name>` for an archive of the folder or its uploads (202); any other name SHALL get 404. `GET /api/admin/backups` SHALL list the names that wait for delete in `deleting`. Each delete SHALL be in the audit log as `backup.delete`. If the server cannot write there, the answer SHALL be 503 `backup_not_ready`.

#### Scenario: Delete an archive
- **WHEN** the admin deletes `dalan-2026-11-28-070000.tar.gz`
- **THEN** the answer is 202, `requests/delete-dalan-2026-11-28-070000.tar.gz` exists, the list has the name in `deleting` and the audit log has `backup.delete`

#### Scenario: A path as a name
- **WHEN** the admin deletes `..%2Fdalan.env`
- **THEN** the answer is 404 and there is no request file

### Requirement: ADM-29 How many backups to keep
`PUT /api/admin/backups/retention` with `{"keep": "count", "value": N}` (keep the newest N) or `{"keep": "days", "value": D}` (keep the last D days), N and D from 1 to 9999, SHALL write the line `count N` or `days D` to `requests/retention` (204); anything else SHALL get 400 `bad_retention`. `GET /api/admin/backups` SHALL return it as `retention` (`{keep, value}`), or null when there is none or the file does not hold such a line. Each change SHALL be in the audit log as `backup.retention`.

#### Scenario: Keep the newest 5
- **WHEN** the admin puts `{"keep": "count", "value": 5}`
- **THEN** `requests/retention` is `count 5`, the list has `retention` `{"keep": "count", "value": 5}` and the audit log has `backup.retention`

#### Scenario: A bad value
- **WHEN** the admin puts `{"keep": "count", "value": 0}` or `{"keep": "weeks", "value": 2}`
- **THEN** the answer is 400 `bad_retention` and there is no file
