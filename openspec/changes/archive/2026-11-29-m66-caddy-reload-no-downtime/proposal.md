# m66: Caddy reloads a new certificate without downtime

## Why
The owner (2026-11-29) saw bots get TLS errors now and then and asked if Dalan's updates cause them. They do not: a
deploy restarts only `dalan`, never Caddy. But a new wildcard certificate (OPS-18) restarts Caddy, because it had
`admin off`: for a few seconds every HTTPS connection is refused. A reload swaps the config with no gap.

## What changes
- OPS-18 (changed): the deploy hook reloads Caddy (`systemctl reload-or-restart caddy.service`), never restarts it.
- Caddy's admin API listens only on a Unix socket in `/run/caddy` (folder mode 700, root and Caddy only); no TCP port.
  `caddy.service` gets `RuntimeDirectory=caddy` and `ExecReload` (`caddy reload --force` on that socket).
- Takes effect after `deploy/install.sh` runs once (it installs the Caddyfile, the unit and the hook).
- No new settings.
