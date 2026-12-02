## 1. Sign and verify
- [x] 1.1 Failing tests: the script's signature checks with the agent; a changed byte fails; a hash matches; the workflow signs with the secret; a server build keeps the signed set (DEL-11)
- [x] 1.2 `scripts/sign-agent.sh`, the release step, `ReleaseManifest` with the owner's public key, `pull-deploy.sh`

## 2. Docs and gate
- [x] 2.1 m100: DEL-11 out (now here), task 1.7 names m108; docs/SERVER.md secret list
- [x] 2.2 CI green on GitHub; review the whole diff; merge; archive m108
- [ ] 2.3 After the merge, a release run signs the files (the owner added the secret on 2026-12-02)
