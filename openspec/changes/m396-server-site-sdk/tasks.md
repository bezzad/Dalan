## 1. Tests first

- [ ] 1.1 Cover signed, unsigned and standalone builds and skipped changes in the pull deploy tests (DEL-25, OPS-29, OPS-17). Confirm the failures in pr-checks.

## 2. Server build

- [ ] 2.1 Reuse the selected door's signed files and keep the first Linux build and standalone fallback.
- [ ] 2.2 Skip changes outside site inputs, compare against the running release and update the server guide.
- [ ] 2.3 Verify the pull deploy and related checks in GitHub CI.
