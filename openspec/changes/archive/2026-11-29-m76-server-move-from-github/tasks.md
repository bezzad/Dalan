# Tasks

Owner asked 2026-11-29 (thread "Move Dalan server to ArvanCloud"). After m75.

- [x] 1. Spec: OPS-24 new
- [x] 2. Test: tests/deploy/server_move_test.sh (in scripts/ci.sh and ci.yml)
- [x] 3. `deploy/move.sh`, `.github/workflows/server-move.yml`, `deploy/ci-ssh.sh` with several servers
- [x] 4. Docs: SERVER.md section 4
- [x] 5. CI green, final review, merge, archive (in the same PR)
- [ ] 6. The owner runs prepare, cutover, DNS, finish, then sets DEPLOY_HOST
