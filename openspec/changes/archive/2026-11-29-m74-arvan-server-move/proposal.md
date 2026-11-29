# m74: Move the server to ArvanCloud

## Why
On 2026-11-29 the server at webdade (80.244.7.112) went down from a hardware fault at the host, with no time to come back.
The owner moves Dalan to an ArvanCloud cloud server. The backups were only on that server, so the newest data may come
back only when the old host does.

A build on the old server (4 GB, no swap) once froze it. OPS-23 caps the build, but a server with no swap still has no
room left for Dalan and PostgreSQL in a peak.

## What changes
- OPS-09: every server with no swap gets a `SWAP_MB` swap file (start 2048; 0 turns it off), not only one with less memory
  than that. The build keeps `MemorySwapMax=0` (OPS-23), so the swap is for Dalan and PostgreSQL.
- docs/SERVER.md: "Move to another provider" checklist (DNS records, mail records, GitHub deploy key and secrets, SMS.ir
  IP list, SSH host key, restore later from the old server), the size of a server, the Arvan steps.
- docs/DESIGN.md: the provider is ArvanCloud. docs/ARCHITECTURE.md decision 79.
- No new setting. `SWAP_MB=0` is a new value of an old one.
