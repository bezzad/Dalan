## ADDED Requirements

### Requirement: CLI-140 Delete and keep on the Backup page
Each row of the Backup page SHALL have Delete, which asks first; a row that waits for delete SHALL say "Deleting…" and have no buttons. A "Daily backup" card SHALL say that a backup is made every day and let the admin keep the newest N backups or the backups of the last D days, and save it; with no choice yet it SHALL say the server's start value (`BACKUP_KEEP_DAYS`, 14 days) is used.

#### Scenario: Delete
- **WHEN** the admin presses Delete on a backup and says yes
- **THEN** the page asks the server to delete it and shows the row as "Deleting…"
