# m69: The backup button says what failed

## Why
The owner (2026-11-29) pressed "Back up now" on dalanet.ir and got "That did not work. Check your connection and try
again." The server could not write `/var/backups/dalan/requests`: those folders and the `dalan.service` that may write
them (`ReadWritePaths`, under `ProtectSystem=strict`) come only from `install.sh`, which had not run since m41. The write
threw, the answer was a bare 500, and the page shows the connection text for every error it does not know.
Also, a run of `install.sh` that changed only `dalan.service` did not restart Dalan, so a new unit waited for the next deploy.

## What changes
- ADM-21 (changed): when the server cannot write the backup folder, Back up now, Upload and Restore answer 503
  `backup_not_ready` with what to do, and the error is logged. No request is written, nothing in the audit log.
- CLI-130 (new): only a call with no answer talks about the connection. An answer with a code the page does not know says
  the server could not do it. `backup_not_ready` says to run `install.sh` again.
- OPS-20 (changed): `setup.sh` restarts Dalan when `dalan.service` changed, as for new settings.
- The owner still runs `install.sh` once on the server (docs/SERVER.md section 4). No new settings.
