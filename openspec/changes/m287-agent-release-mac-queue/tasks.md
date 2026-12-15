## 1. Release
- [x] 1.1 `.github/agent-systems.json`: osx-arm64 on macos-26-intel / macos-15-intel with `"cross": true` (DEL-21)
- [x] 1.2 `agent-release.yml` passes `--no-run` for a cross-built system; `agent_smoke_test.sh --no-run` checks the CPU
- [x] 1.3 `tests/delivery/ci_workflow_test.sh`: no system waits for an arm64 Mac (DEL-21)
- [ ] 1.4 After merge: an agent-release run on main ends green
