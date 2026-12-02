# m105: install the agent from the sites domain (console prerequisite 1.8)

## Why
Decision 6 of m100: the first install comes from `dalans.ir` with `curl`. The owner (2026-12-01, Q2) wants the scripts on
both domains. Today they are only on `Admin:SiteUrl` (`dalanet.ir`, AGT-10); the root of `dalans.ir` is the demo host
(SITE-18), which answers 404 for these paths.

## What changes
- AGT-29 (from m100, now with its test): the demo host (`Sites:DemoHost`, set to the sites domain by `deploy/setup.sh`)
  answers `/install.sh`, `/install.ps1`, `/agent.Dockerfile` and `/downloads/<file>` before any demo, with its own
  address in the scripts. The same files and the same list of allowed names as AGT-10.
- No new setting, no client change.
