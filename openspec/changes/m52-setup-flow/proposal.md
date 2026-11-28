# m52: the bot and site guides are setup flows; Raspberry Pi and Docker

## Why
The owner (2026-11-28, screenshots of ngrok's "Share localhost"): setting up a bot or a site should be one page of
numbered steps, not our stepper: pick the device (or the library for a bot), add the key or token, start it and see
"waiting…" turn into the live app, then see its traffic. The person may set it up on a board with no browser (IoT),
so the page itself watches for the device. The target grows to personal users with a cheap always-on home device:
Raspberry Pi, Docker, Linux boards.

## What changes
- CLI-111 (new): `/guide/site` and `/guide/bot` are setup flows: every step on the page, numbered down the start side;
  a device or library picker; one-line commands with Copy; a key or token behind dots until the eye; a live "waiting"
  box; a live traffic table for a site.
- SITE-27 (new): the last requests of each site, in memory, for its owner (`GET /api/sites/{id}/requests`). New
  setting `Sites:TrafficRequests` (default 50; 0 keeps none).
- AGT-18 (new): the agent for ARM64 Linux (Raspberry Pi), built on GitHub's ARM machine; `install.sh` takes it;
  `/agent.Dockerfile` builds the agent image from Dalan's own files.
- CLI-38, CLI-64, CLI-102, DEL-08 changed; CLI-65 (key modal) removed. The login guide keeps the stepper.
- docs/UI.md: a "Setup flow" part.

## Not now
- FreeBSD: .NET has no FreeBSD build of the agent (Native AOT), so the install line says there is no agent for it.
- 32-bit Raspberry Pi systems: the install line asks for the 64-bit Raspberry Pi OS.
