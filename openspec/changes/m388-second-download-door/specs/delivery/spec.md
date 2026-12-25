## ADDED Requirements

### Requirement: DEL-25 Each door has its own folder on the server
`deploy/agent-deploy.sh` SHALL put a signed release of version 3 or higher in the running release's `agent-v3` folder and any other in `agent` (AGT-40), and SHALL NOT touch the other one. A manifest with no x.y.z version SHALL stop it. The server's own build (OPS-16) and a release from another computer (DEL-06) SHALL keep both folders, each as DEL-11 says. The Linux agent of the server's own build SHALL go in the folder of the version in `agent/VERSION`.

#### Scenario: A 3.x release
- **WHEN** the agent release sends 3.0.0
- **THEN** `agent-v3` has it, and every file in `agent` is the one before

#### Scenario: A site build
- **GIVEN** the running release has signed files in `agent` and `agent-v3`
- **WHEN** the server builds and deploys a new main
- **THEN** the new release has the same files in both

### Requirement: DEL-26 The bridge version is kept in a GitHub Release
Workflow `agent-keep` SHALL start by itself after each successful agent release (DEL-15). When the released commit has the file `agent/BRIDGE`, it SHALL read the six agent files, `manifest.json` and `manifest.sig` from the site's old door, check the signature with the agent's public key, every hash and that the version is the one of that commit, and keep them in the GitHub Release `agent-v<version>`, not marked as the latest. With no such file it SHALL keep nothing. It SHALL NOT have the signing key or a login to the server.

#### Scenario: A normal version
- **WHEN** an agent release of a commit with no `agent/BRIDGE` ends
- **THEN** no GitHub Release is made

#### Scenario: The bridge
- **WHEN** an agent release of a commit with `agent/BRIDGE` ends
- **THEN** the Release `agent-v<version>` has the eight files that the site serves

#### Scenario: A changed file
- **GIVEN** one file from the site does not match the signed manifest
- **WHEN** the workflow runs for the bridge
- **THEN** it fails and keeps nothing
