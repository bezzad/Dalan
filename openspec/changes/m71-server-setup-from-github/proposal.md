# m71: Server setup from GitHub

## Why
The owner (2026-11-29) wants `install.sh` to run from GitHub, not from their computer. New units and folders reach the
server only when `install.sh` runs (m69 showed it: the backup folders were missing for weeks).

## What changes
- OPS-21 (new): workflow `server-setup` runs `deploy/install.sh` on a GitHub runner after a merge to main that changes
  the setup, and by hand. `deploy/ci-ssh.sh` writes the root key and the pinned host key, and fails with what to do
  when GitHub cannot reach the server, the key is refused or the host key differs.
- New secret `SERVER_ROOT_SSH_KEY`; `DEPLOY_HOST` (the server), `DEPLOY_KNOWN_HOSTS` and `ARVAN_API_KEY` as before. New
  optional variables `SITE_DOMAIN`, `API_DOMAIN`, `SITES_DOMAIN`. The code still reaches the server by OPS-16.
