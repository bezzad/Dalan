# m85: Units and tools update themselves

## Why
Owner (2026-11-30): "why does any update need my manual work?" The server deploys main by itself (OPS-16), but the
deploy user cannot write `/etc/systemd/system` or `/opt/dalan/tools`, so a change to a unit file (like m84's
`dalan.service`) or to a root tool (`backup.sh`, `prune.sh`, ...) waited for a run of `install.sh`.

## What changes
- OPS-27: after a good deploy, `pull-deploy.sh` copies the commit's `deploy/*.service|timer|path|sh` to
  `/opt/dalan/staged` and writes `staged/stamp`. `dalan-units.path` (root) then runs `units.sh`: it takes only Dalan's
  own unit and tool names, only regular files up to 64 KB (no link), and only units this server already has. Changed
  units: `daemon-reload`, `try-restart` of dalan and caddy, `restart` of an enabled timer or path.
- setup.sh and install.sh install `units.sh`, `dalan-units.path` and `dalan-units.service` (one last `install.sh` run).

## Decisions (owner chose this, 2026-11-30)
- The cost: whoever can merge to main can change what root runs through these units and tools. Accepted by the owner;
  the deploy user could already replace `/opt/dalan/tools` (it owns `/opt/dalan`).
- A new unit is not installed by itself: it may need setup (a key, a domain, PULL_DEPLOY); the journal names it.
- No unit is removed by itself. The Caddyfile and `/etc/dalan` stay with setup.sh.
