# m76: Move to a new server from GitHub

## Why
The owner moves Dalan from webdade (80.244.7.112, back after a hardware fault) to an ArvanCloud server, and wants GitHub to
do the work instead of many commands by hand (2026-11-29). The data must move too: the backups are only on the old server.

## What changes
- OPS-24 (new): workflow `server-move`, by hand, steps `prepare`, `cutover`, `finish` (`deploy/move.sh`). The old server's
  deploy key and GitHub key go to the new one, so GitHub needs no new deploy key. A failed cutover starts the old server again.
- With `ARVAN_API_KEY`, cutover moves the A records that hold the old address at ArvanCloud (the owner asked, 2026-11-29).
- `deploy/ci-ssh.sh` takes more than one server (the same key, each host key pinned).
- The owner still: puts the root public key on the new server, adds its `ssh-keyscan` output to `DEPLOY_KNOWN_HOSTS`,
  and sets `DEPLOY_HOST` after the move.
- No new setting.
