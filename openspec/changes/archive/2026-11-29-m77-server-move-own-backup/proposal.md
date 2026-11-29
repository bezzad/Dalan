# m77: Server move with the owner's own backup

## Why
The owner took a backup himself and wants to restore it on the new server; GitHub should not log in to the old server
(2026-11-29, decision in the thread). `prepare` and `cutover` need root on the old server.

## What changes
- OPS-24: two more steps of `server-move`. `install`: `install.sh` on the new server only, the deploy key from the public key
  of `DEPLOY_SSH_KEY`, prints the new GitHub key. `dns`: the A records move to the new server, then `finish`.
- The owner adds the GitHub key and restores the backup between them. No new setting.
