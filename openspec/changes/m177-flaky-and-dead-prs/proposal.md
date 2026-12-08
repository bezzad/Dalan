# m177: a flaky reload test, and links to no pull request

## Why
- Owner (2026-12-08): "Fix it". The Caddy reload test (OPS-18) failed twice in one run of PR 410 and passed on a fresh
  run: one request out of hundreds, cut at the reload instant; the test did not say why.
- A session that read the console tests got `https://github.com/o/r/pull/7` watched for 24 hours: `gh` cannot find it.

## What changes
- OPS-18 test: a cut request is tried once more at once (a browser does the same); one that fails twice fails the test
  and prints curl's error code.
- CON-92: a link `gh` cannot resolve at its first check is dropped; another `gh` error keeps it for a later check.

## Not changing
- The old `dalan` launcher (2.9.0, before AGT-33) in `~/.local/bin` was replaced on the owner's PC by hand; only
  installs from before 2.10.0 have it.
