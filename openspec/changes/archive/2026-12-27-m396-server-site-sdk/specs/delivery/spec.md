## MODIFIED Requirements

### Requirement: DEL-25 Each door has its own folder on the server
`deploy/agent-deploy.sh` SHALL require x.y.z in the signed manifest and update only `agent-v3` for 3 or higher, `agent` otherwise (AGT-40). Server and fallback deploys SHALL keep both signed sets (DEL-11). For the door selected by `agent/VERSION`, the server SHALL reuse signed files without building the agent and build Linux x64 only before its first signed release. The standalone fallback SHALL always build Linux x64 (DEL-06).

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
