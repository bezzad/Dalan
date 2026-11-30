# m86: Cookie keys in the state folder, with no unit change

## Why
m84 (OPS-26) put the key folder in `dalan.service`, so it reached the server only after a run of `install.sh`. Owner
(2026-11-30): an update should not need manual work.

## What changes
- OPS-26: with `Dalan:KeyFolder` empty, the keys go to `$STATE_DIRECTORY/keys`. systemd sets `STATE_DIRECTORY`
  (`/var/lib/dalan`) for the unit's `StateDirectory=dalan`, so the running unit needs no change: the next deploy has it.
- `dalan.service` no longer sets `Dalan__KeyFolder`.
