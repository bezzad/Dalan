## 1. Build and serve
- [x] 1.1 Failing tests: the workflow builds the file, the server offers it, `install.ps1` picks it on ARM64 (DEL-12)
- [x] 1.2 The `windows-11-arm` job, `AgentDownloads.Files`, `install.ps1`

## 2. Docs and gate
- [x] 2.1 m100: DEL-12 out (now here), task 1.6 names m106; docs/SERVER.md lists it
- [x] 2.2 CI green on GitHub; review the whole diff; merge; archive m106
- [ ] 2.3 A release run builds the file on GitHub (owner's ARM PC not needed)
