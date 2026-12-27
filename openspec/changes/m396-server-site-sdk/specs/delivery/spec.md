## MODIFIED Requirements

### Requirement: DEL-25 Each door has its own folder on the server
`deploy/agent-deploy.sh` SHALL put a signed release of version 3 or higher in the running release's `agent-v3` folder and any other in `agent` (AGT-40), and SHALL NOT touch the other one. A manifest with no x.y.z version SHALL stop it. The server's own build (OPS-16) and a release from another computer (DEL-06) SHALL keep both folders, each as DEL-11 says. For the folder selected by `agent/VERSION`, the server SHALL reuse the signed files without building the agent. Before its first signed release, the server SHALL build Linux x64 for that folder (DEL-08). The standalone fallback build (DEL-06) SHALL still build Linux x64.

#### Scenario: A 3.x release
- **WHEN** the agent release sends 3.0.0
- **THEN** `agent-v3` has it, and every file in `agent` is the one before

#### Scenario: A site build
- **GIVEN** the running release has signed files in `agent` and `agent-v3`
- **WHEN** the server builds and deploys a new main
- **THEN** the new release has the same files in both and the server builds no agent

#### Scenario: First release for a door
- **GIVEN** the selected folder has no signed release, even if the other folder has one
- **WHEN** the server builds the site
- **THEN** it builds Linux x64 for the selected folder and keeps the other folder's files

#### Scenario: Fallback build
- **WHEN** another computer builds the release without the server's current folder
- **THEN** it includes a Linux x64 agent for the selected door
