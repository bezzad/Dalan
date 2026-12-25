## Why

`dalan` will become a slim program with no console inside (approved plan, step 5 of the console split). An installed `dalan` reads only `/downloads/manifest.json`: if the slim one came there, every old version would jump onto it at once and lose its console, even where GitHub is closed. So the old address must stay on the last full version (the bridge) for ever, and the slim one needs an address of its own, before either of them exists.

## What Changes

- A second download door, `/downloads/v3/<file>`, from the folder `agent-v3` next to `agent`. `/downloads/<file>` does not change (AGT-40).
- The v3 door is empty now. While it is empty it answers with the signed release of the old door, so a program that asks it with today's strict check hears "up to date".
- `install.sh` and `install.ps1` know both doors. While v3 is empty they do what they do today. Once it is open, a new install takes v3, and a computer with a `dalan` older than 3 stays on the old door, so it passes the bridge (AGT-41).
- The server offers a 3.x agent the release of its own door (SITE-77).
- The agent release puts a 3.x release in `agent-v3` and any other in `agent`; the server's own build and a release from another computer keep both folders (DEL-25).
- A server move copies both signed folders to the new server. Until now a move lost the signed files until the next agent release (OPS-24).
- The files of a version marked as the bridge are kept in a GitHub Release by themselves (DEL-26). No version is marked now.

Not in this change: the bridge itself, a 3.x file, any change of `agent/`.

## Capabilities

### New Capabilities

### Modified Capabilities

- `agent`: AGT-40, AGT-41.
- `sites`: SITE-77.
- `delivery`: DEL-25, DEL-26.
- `operations`: OPS-24.

## Impact

`src/Sites/Dalan.Sites/Downloads`, `Tunnel/AgentReleases.cs`, `deploy/{agent-deploy,deploy,pull-deploy,move}.sh`, `scripts/{build-release,keep-bridge}.sh`, workflow `agent-keep`, docs. No new setting. An installed `dalan` gets byte for byte today's answers.
