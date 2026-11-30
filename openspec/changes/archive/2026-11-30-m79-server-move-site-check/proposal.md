# m79: Server move checks the front page

## Why
The real move (2026-11-30) worked, but step `dns` failed at its last check: it asked `https://<site>/health`, which is 404 from outside on purpose (OPS-06).

## What changes
- OPS-24: `finish` checks `https://<site>/`. Docs and DESIGN.md: the new server 95.38.185.233. No new setting.
