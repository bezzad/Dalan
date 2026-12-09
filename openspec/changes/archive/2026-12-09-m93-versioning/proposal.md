# m93: versions by kind of change; the changelog shows only main and major releases

## Why
The owner (2026-11-30) saw the changelog: every commit counted up the last number, and spec archives filled the list.
He wants a feature or a fix to raise the major number, docs and spec work only the revision, and the changelog to show
only main and major releases.

## What changes
- OPS-17 (modified): the version is `v<main>.<major>.<revision>`. `VERSION` holds main (`1.1` becomes `1`; main stays 1).
  A commit that changes only `openspec/`, `docs/` or `*.md` raises the revision; any other commit raises major and sets
  the revision to 0. The kind comes from the files a commit changes, not its title. The live version goes from
  `v1.1.126` to about `v1.89.0`: it still counts up.
- CLI-145 (modified): the changelog lists only revision-0 releases; docs-only commits have no entry.
- `deploy/version.sh` and `client/src/changelog.ts` count the same way; a client test compares them on the last commits.
- No new setting.
