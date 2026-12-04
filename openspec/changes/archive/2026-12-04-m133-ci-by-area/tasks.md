# Tasks

- [x] 1. Spec DEL-14 to DEL-18; DEL-01, 06, 08, 10, 11, 13 changed
- [x] 2. Tests first: tests/delivery/ci_workflow_test.sh (areas, result job, agent release), version and deploy tests
- [x] 3. `pr-checks.yml` (from `ci.yml`), area scope, result job; references to `ci.yml` follow
- [x] 4. `agent/VERSION`, `deploy/version.sh` with a path, `deploy/agent-deploy.sh`, `agent-release.yml`
- [x] 5. `deploy.sh` keeps the signed agent files; docs (TESTING, SERVER, ARCHITECTURE decision), CLAUDE.md rule 11
- [x] 6. CI green, merge (PR 310, 312), first agent release agent-v2.0.0, archive
