# m82: Delete a backup, and how many the daily backup keeps

## Why
Owner (2026-11-30), from the Backup page: there is no way to delete a backup, and the daily backup (`dalan-backup.timer`)
keeps every archive for `BACKUP_KEEP_DAYS` (14) days, a setting only root can change on the server. The owner wants a
Delete button, and to choose on the page how many backups to keep: a count, or a number of days.

## What changes
- ADM-28: `DELETE /api/admin/backups/{name}` asks root to delete that archive (`requests/delete-<name>`); the list says
  which ones wait.
- ADM-29: `PUT /api/admin/backups/retention` with `{"keep": "count"|"days", "value": N}` writes `requests/retention`; the list
  shows it.
- OPS-25: `deploy/prune.sh` (root, `dalan-prune.path`) deletes the asked archives, then keeps the archives by the
  retention: the newest N, or those of the last D days. The newest archive is never deleted by the retention.
- OPS-11: `backup.sh` runs `prune.sh` after each backup instead of its own `find -mtime`.
- CLI-140: the Backup page has Delete on each row (with a question) and a "Keep" card.

## Decisions (owner reviewed 2026-11-30: option A, on the page)
- The server still never deletes root's files: it only writes request files, as for backup and restore (OPS-20). A run
  of `install.sh` installs the new units.
- `requests/retention` is written by the dalan user, so root reads only its first line and only `count|days <1-9999>`;
  anything else, or no file, falls back to `BACKUP_KEEP_DAYS`.
- Saving the retention applies it at once (the path unit watches the file), not only at the next backup.
- No new setting: the value is the admin's choice on the page; `BACKUP_KEEP_DAYS` stays the start value.
