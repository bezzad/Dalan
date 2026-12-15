## ADDED Requirements

### Requirement: DEL-21 The macOS arm64 agent is built on an Intel Mac
The agent release SHALL build `dalan-macos-arm64` with Native AOT on an Intel Mac (`macos-26-intel`, fallback
`macos-15-intel`), so no job waits for an arm64 Mac, which GitHub often does not give. The file is not run there; the
smoke test SHALL check that it is an arm64 file.

#### Scenario: No arm64 Mac
- **GIVEN** GitHub has no free arm64 Mac
- **WHEN** an agent release runs
- **THEN** `dalan-macos-arm64` is built on an Intel Mac, its CPU is checked, and the run ends green

#### Scenario: A file for the wrong CPU
- **WHEN** the cross-built file is not an arm64 file
- **THEN** its job fails and nothing reaches the server

## MODIFIED Requirements

### Requirement: DEL-08 The agent for every system ships with the server
The server's `agent` folder (`Sites:AgentFolder`, AGT-10) SHALL hold the agent, built with Native AOT on its own system and CPU (`dalan-macos-arm64` on an Intel Mac, DEL-21): `dalan-linux-x64`, `dalan-linux-arm64` (AGT-18), `dalan-windows-x64.exe`, `dalan-windows-arm64.exe` (DEL-12), `dalan-macos-arm64` and `dalan-macos-x64`, all from one agent release (DEL-15). Before the first signed release, the server's own build SHALL give `dalan-linux-x64`; a build that cannot make a file SHALL keep the one of the running release (OPS-16).

#### Scenario: Deploy
- **WHEN** an agent release ends
- **THEN** the server's agent folder has the six files and their signed manifest

#### Scenario: The server's own build
- **GIVEN** the running release has the signed agent files
- **WHEN** the server builds and deploys a new main
- **THEN** the new release has the same agent files

### Requirement: DEL-18 The agent release tries a system again
In the agent release, a system whose job fails or gets no machine SHALL be built once more in the same run (macOS on its fallback image). The files SHALL reach the server only when all six are there.

#### Scenario: No Mac machine comes
- **GIVEN** a macOS job is cancelled without a machine
- **WHEN** the first round ends
- **THEN** it is built again on the fallback macOS image, and the release goes on when that passes

#### Scenario: A file is missing
- **WHEN** a system fails twice
- **THEN** nothing reaches the server and the run fails
