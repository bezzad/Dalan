# m109: the server tells the agent of a new version (console prerequisite 2.1)

## Why
Decision 7 of m100: the server says a new version is out and enforces a minimum version. The agent needs a version that
compares (today every agent says 0.1.0) and the server needs to know the newest one.

## What changes
- DEL-13 (new): a release run builds every agent file with the release commit's version (OPS-17, `deploy/version.sh`,
  without the `v`), so `dalan version` prints for example `dalan 1.250.0`, and the signed manifest (DEL-11) carries it.
- SITE-43 (from m100, now with its test): the agent sends `version` with the session open. The server reads the version of
  its signed `agent/manifest.json`; when it is newer, the answer has `update: {version, min_version}` and the agent
  prints one line. An agent older than the new setting `Sites:AgentMinVersion` (start empty: none), or one with no
  version while it is set, gets 426 `update_required` with the install command; its sites stay offline.
- Design change from m100: no push on the open session. Every release restarts the server, so every agent opens a new
  session and hears of it there; the setting was `Agent:MinVersion` and is `Sites:AgentMinVersion`, as Sites owns the
  tunnel.
- New setting: `Sites:AgentMinVersion` (text, empty). The download and install of the update are m100 task 2.2.
