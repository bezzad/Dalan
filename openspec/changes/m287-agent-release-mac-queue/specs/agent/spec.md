## MODIFIED Requirements

### Requirement: AGT-01 One file, no .NET
The agent SHALL be published with Native AOT as one executable per system that runs with no .NET installed. The build SHALL fail on any trim or AOT warning.

#### Scenario: Linux build
- **WHEN** CI publishes the agent for linux-x64
- **THEN** it is one file, there is no warning, and `dalan version` runs on a machine with no .NET

#### Scenario: macOS build
- **WHEN** CI publishes the agent for osx-x64 and osx-arm64 on an Intel Mac (DEL-21)
- **THEN** each is one file, there is no warning, `dalan version` runs for osx-x64, and the osx-arm64 file is an arm64 file
