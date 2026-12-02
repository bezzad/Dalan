## ADDED Requirements

### Requirement: DEL-11 A signed release manifest
A release run (DEL-10) SHALL write `agent/manifest.json` (the agent's version and the SHA-256 of each agent file) and `agent/manifest.sig`, an ECDSA P-256 signature of it made with the repository secret `AGENT_SIGNING_KEY`, which never reaches the server; a release with no key SHALL stop. The agent SHALL hold the public key and accept only a manifest that it verifies. A server build (OPS-16) SHALL keep the signed files of the running release.

#### Scenario: Release
- **WHEN** a release is built
- **THEN** the signature of `manifest.json` checks with the agent's public key, and each hash matches its file

#### Scenario: Changed file
- **GIVEN** a signed manifest
- **WHEN** one byte of the manifest is changed
- **THEN** the agent does not accept it

#### Scenario: Server build
- **GIVEN** a running release with a signed manifest
- **WHEN** the server builds a new main
- **THEN** the new release has the same signed agent files and manifest, not its own build of the Linux agent
