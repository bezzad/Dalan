## 1. Tests first

- [ ] 1.1 `tests/contract/console_contract.sh`, wired into `pr-checks` and `agent-release` (DEL-22)
- [ ] 1.2 A second console leaves `runtime/` alone (CON-469)
- [ ] 1.3 The agent's half: pause, exit codes, closed until `ready`, busy (AGT-38, AGT-39)

## 2. Build

- [ ] 2.1 `Console/Tunnel.cs`, `prepare --json`, the port first (CON-468, CON-469)
- [ ] 2.2 `ConsoleProgram.cs`, `Program.cs`, `TunnelClient.cs` (AGT-38, AGT-39, CON-29, CON-85)
- [ ] 2.3 `docs/CONSOLE-CONTRACT.md`, `docs/CONSOLE.md`, `docs/ARCHITECTURE.md`, the console's checklist
- [ ] 2.4 The contract test on Linux, Windows and macOS
