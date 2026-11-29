# Tasks

Owner asked 2026-11-29 (thread "Fix admin backup button error"). After m68.

- [x] 1. Spec: ADM-21, ADM-22, OPS-20 changed; CLI-130 new
- [x] 2. Tests: BackupTests (a folder the server cannot write), client errors.test.ts, setup_test (a new unit restarts Dalan)
- [x] 3. BackupEndpoints 503 `backup_not_ready`; client texts; setup.sh hashes dalan.service
- [x] 4. Docs: SERVER.md section 4
- [x] 5. CI green, final review, merge (#180), archive. The owner runs `install.sh` once on the server
