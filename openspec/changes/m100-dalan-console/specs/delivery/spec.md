## ADDED Requirements

### Requirement: A signed release manifest (DEL-11)
Every release SHALL have `agent/manifest.json` (version, and the name and SHA-256 of each agent file) and `agent/manifest.sig`, an ECDSA P-256 signature made in CI with a key that is a CI secret and never on the server. No code-signing certificate is used.

#### Scenario: Release
- **WHEN** a release is built
- **THEN** the signature of `manifest.json` checks with the agent's public key, and each hash matches its file

### Requirement: The agent for Windows on ARM (DEL-12)
A release run (DEL-10) SHALL also build `dalan-windows-arm64.exe` on a Windows ARM64 runner, and `install.ps1` SHALL take it on an ARM64 Windows.

#### Scenario: Windows ARM
- **WHEN** a release is built
- **THEN** its `agent` folder has `dalan-windows-arm64.exe`
