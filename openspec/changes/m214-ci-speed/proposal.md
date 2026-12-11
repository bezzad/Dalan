# m214: Faster CI

## Why
The owner finds CI slow (2026-12-11), even for a pull request that changes only tests. Measured on the runs of
2026-12-10 and 11: a server change waited about 11 minutes (Identity tests 8 minutes), an agent change about 10
(the agent built inside the build job, before the tests could start), and an agent release often 20 to 45 minutes
(a macOS queue, and the release waiting for the server's own build of the same merge).

## What changes
- Tests: endpoints made at build time and test databases copied from a migrated template (no rule; PR 468).
- DEL-14: a change of only a test project runs only that project's group.
- DEL-20 (new): the agent is built on its own machine next to the build; NuGet, npm and the browser come from a cache.
- Later in this change (tasks.md): the agent release does not wait for a server build of an agent-only merge.

## Kept
The Result check (DEL-17), ui-test stays advisory, no branch protection, the per-area version streams (OPS-17, DEL-16).
