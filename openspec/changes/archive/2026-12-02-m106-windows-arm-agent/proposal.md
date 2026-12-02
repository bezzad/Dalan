# m106: the agent for Windows on ARM (console prerequisite 1.6)

## Why
Decision 2 of m100: one file per system and CPU, x64 and arm64 on Windows, macOS and Linux. Windows on ARM (Surface,
Snapdragon laptops) is the only one missing; today `install.ps1` gives such a PC the x64 file, which runs only under
emulation.

## What changes
- DEL-12 (from m100, now with its test): the release run builds `dalan-windows-arm64.exe` on GitHub's
  `windows-11-arm` runner and runs its smoke test there; the server offers it; `install.ps1` picks it when
  `PROCESSOR_ARCHITECTURE` (or `PROCESSOR_ARCHITEW6432` in a 32-bit shell) is `ARM64`.
- No new setting. The file appears on the server after the next release run.
