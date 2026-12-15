# m287: the agent release does not wait for an arm64 Mac

## Why
Since 2026-12-14 GitHub's arm64 Macs (`macos-26`, `macos-15`) often give no machine: the job waits 15 minutes and is
cancelled ("not acquired … capacity constraints"). A cancelled job makes the whole `agent-release` run red, even when the
second try (DEL-18) builds the file and the release reaches the server (run 49423302309, commit 47b7e872, agent-v2.146.0
on the server but the run failed). When both tries get no machine, there is no release at all (run 49318591542).
`continue-on-error` does not help: a cancelled job still ends the run as cancelled (tried on a branch).

## What changes
- DEL-21: `dalan-macos-arm64` is built with Native AOT on an Intel Mac (`macos-26-intel`, fallback `macos-15-intel`),
  like `dalan-macos-x64`. An Intel Mac cannot run an arm64 file, so the smoke test checks the file's CPU instead.
- AGT-01 macOS scenario: osx-x64 runs on its Mac; osx-arm64 is checked for its CPU.
- DEL-08 names the exception; DEL-18 scenario no longer depends on an arm64 Mac.

No new setting.
