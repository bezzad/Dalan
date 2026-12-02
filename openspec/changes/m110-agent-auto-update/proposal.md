# m110: the agent updates itself (console stage 2, task 2.2)

## Why
Decision 7 of m100: agents update by themselves, safely. m107 gave the launcher and the versions folder, m108 the signed
manifest, m109 the `update` notice. This milestone downloads, checks and switches, and goes back when the new version fails.

## What changes
- AGT-26 (from m100): under the launcher (`dalan start`, the service), on `update` the agent downloads `manifest.json`,
  `manifest.sig` and its own file from `/downloads` of its Dalan server, checks the signature with the public key inside
  it and the file's SHA-256, puts it in `versions/<version>/`, waits until no visitor request came for
  `idle_seconds`, then leaves with exit code 75 so the launcher switches. A 426 `update_required` updates at once.
  `dalan update` does the same by hand, prints each step, and makes the new version current.
- AGT-30 (from m100): the launcher switches `current` and gives the new version `health_seconds` to open its tunnel (it
  writes `healthy` in its folder); if it does not, the launcher puts `current` back and prints the rollback.
- The server serves `manifest.json` and `manifest.sig` under `/downloads`, and the `update` answer carries
  `idle_seconds` and `health_seconds`.
- New settings: `Sites:AgentUpdateIdleSeconds` (120) and `Sites:AgentUpdateHealthSeconds` (60), in Sites as m109 did
  for `Sites:AgentMinVersion` (m100 named them `Agent:...`).
- Not here: the `failure` / `rollback` / `blocked` reports and the antivirus warning (AGT-27, AGT-28) go with the admin
  statistics in m111 (task 2.3). The console session and shell do not exist yet; when they do, they count as not idle.
