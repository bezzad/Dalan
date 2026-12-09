# Tasks

Owner asked 2026-11-30: "change major version on feature/bugs changes and change revision no on archive spec or
documentation updates ... change log just display main and major updates". Plan OK-ed the same day.

- [x] 1. `deploy/version.sh`: v<main>.<major>.<revision> from the files of each commit (OPS-17); deploy tests
- [x] 2. `client/src/changelog.ts` and `client/history.ts`: the same count; only revision-0 entries (CLI-145); tests
- [x] 3. `VERSION` holds main only (`1`); docs/SERVER.md
- [x] 4. Archive m92 (the owner saw the changelog live)
- [x] 5. Check the live version and the changelog, then archive this change
