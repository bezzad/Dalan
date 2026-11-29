# m73: Deploys keep the site up

## Why
On 2026-11-29 (15:45 UTC) dalanet.ir was down, and so were port 443, port 22 and ping, from Iran and abroad. A Dalan
restart does not close SSH, so the whole server froze. Likely cause (not proven): the server's own build after PR #182
(`dalan-pull.service`: dotnet publish, npm tests, the release smoke test, the Native AOT agent with clang) on a 4 GB server
with no swap. Nothing limits the build's memory, so the kernel had nothing left for SSH or Caddy.

Also, each deploy runs `systemctl restart dalan`: Caddy answers 502 while the old process stops and the new one starts,
then Dalan answers 503 `not_ready` until its start-up work is done (OPS-08). Visitors see an error page for a few seconds.

Two Dalan processes side by side (blue-green) is not an option: the bot queue, the live-update notifier, TunnelHub and
BotPresence live in memory ("one process in version 1", docs/ARCHITECTURE.md). Messages taken by one process would be
missing from the other's queue.

## What changes
- OPS-22 (new): Caddy holds each request while Dalan is down or `/ready` says no, and sends it when Dalan is ready, for at
  most `DALAN_UPSTREAM_WAIT` (start 60s, more than `Dalan:ShutdownTimeoutSeconds`). Caddy asks `/ready` every second,
  straight on the upstream address, so the public 404 for probes (OPS-06) stays.
- OPS-23 (new): the build has a memory cap and a low priority: `dalan-pull.service` `MemoryHigh=2G`, `MemoryMax=2560M`,
  `MemorySwapMax=0`, `CPUWeight=20`, `OOMScoreAdjust=500`; `dalan.service` `OOMScoreAdjust=-500`. `pull-deploy.sh` turns off
  the MSBuild node reuse, the MSBuild server and the shared compiler, so no build server stays in memory. A build that hits
  the cap is killed and the running release stays (OPS-16).
- OPS-21 is taken by the open PR #186 (m71), so the new rules are OPS-22 and OPS-23.
- New setting: `DALAN_UPSTREAM_WAIT` (Caddy environment, start `60s`).
- The Caddyfile and the units reach the server only by `install.sh` (or the server-setup workflow of PR #186). The
  `pull-deploy.sh` change reaches it with the next build.
