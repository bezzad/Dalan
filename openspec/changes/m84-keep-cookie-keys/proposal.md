# m84: Cookie keys survive a restart

## Why
Owner (2026-11-30): a site behind "Only me, with my passkey" asks for the passkey again every few minutes, though a
passkey login lasts `Sites:PasskeyLoginHours` (12). The passkey session, the site login ticket (SITE-26) and the file
view links are protected with ASP.NET Data Protection. On the server the `dalan` user has no home folder
(`ProtectHome=true`), so the key ring lives only in memory: each restart (every deploy of main, OPS-16) makes new keys
and every such cookie stops working.

## What changes
- OPS-26: the key ring is kept in the folder `Dalan:KeyFolder` under one application name, so a restart or a new
  release reads the same keys. Empty: ASP.NET's default place (development and tests).
- `deploy/dalan.service`: `Dalan__KeyFolder=/var/lib/dalan/keys` (in `StateDirectory`, so the daily backup and the
  restore already take it).

## Decisions
- No new admin setting: a folder on the server, like `Relay:FileFolder`.
- The keys are not encrypted at rest: the folder is the `dalan` user's only (0700), like the other secrets there.
