## Why
`dalan update` downloaded version 1.142.1 again and said "ready" while 1.142.1 already ran (owner, 2026-12-04). The `dalan` a user types can be an older first copy: the launcher runs the newer file from the versions folder, so the update compared with the old copy's own version.

## What changes
AGT-32 (new): `dalan update` compares the release with the newer of its own version and the one the launcher runs (`current`), number by number. Same or newer: no download, "Already up to date". Only a larger release is downloaded.

## Impact
`agent/Dalan.Agent` (Launcher, Updater, Program, AgentVersion), `tests/Dalan.Sites.Tests`, `openspec/specs/agent`. The agent's text stays English (the CLI has no other language). No new setting.
