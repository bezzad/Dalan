## 1. Faster .NET tests (PR 468)
- [x] 1.1 `EnableRequestDelegateGenerator` for the servers; test databases from a migrated template

## 2. pr-checks (DEL-14, DEL-20)
- [x] 2.1 Test-only changes run only their group (`scripts/ci-scope.sh`, `build=` output)
- [x] 2.2 Agent job on its own machine; NuGet, npm and Playwright caches
- [x] 2.3 Compare timings on the PR

## 3. Agent release (OPS-29)
- [x] 3.1 The server skips its build for a merge that changes no file of the site
- [x] 3.2 The publish job waits as long as the server lock (no timeout before LOCK_WAIT)

## 4. Close
- [x] 4.1 Archive the change
