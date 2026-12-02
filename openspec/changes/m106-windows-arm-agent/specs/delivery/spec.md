## ADDED Requirements

### Requirement: DEL-12 The agent for Windows on ARM
A release run (DEL-10) SHALL also build `dalan-windows-arm64.exe` with Native AOT on a Windows ARM64 runner, the server SHALL offer it (AGT-10), and `install.ps1` SHALL take it on an ARM64 Windows and `dalan-windows-x64.exe` on any other.

#### Scenario: Windows ARM
- **WHEN** a release is built
- **THEN** its `agent` folder has `dalan-windows-arm64.exe`, and `install.ps1` on a Windows ARM64 PC downloads it
