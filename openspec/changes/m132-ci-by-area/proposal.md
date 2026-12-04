# m132: CI by changed area, and the agent's own release and version

## Why
Owner (2026-12-04): a small change (a button text, the 404 page) ran the whole CI and, after the merge, a full release:
agents for Mac, Windows and ARM, Docker and every test again, 1 to 2 hours, and it often failed because no macOS
machine came (3 of the last 5 failed runs on main: `macos-26` never got a runner and was cancelled after 15 minutes).
The site does not need a CI release at all: the server builds main itself (OPS-16). The agent (`dalan`) had the
site's version, so it changed with every site commit, and a new agent waited for a full release.

## What changes
- DEL-14, DEL-17 (new): workflow `pr-checks` (was `ci`) still runs by hand once per pull request, Linux only, and runs only the
  parts the branch changed: Web (`client/`, `ui/`), Server (`src/`, .NET tests), Agent (`agent/`), and always Specs and
  scripts. A file of no known part runs everything. One last job, `result`, is the one check to read before a merge.
- DEL-15, DEL-18 (new): workflow `agent-release` builds the agent for every system, signs it and replaces only the server's
  agent folder (`deploy/agent-deploy.sh`), then tags `agent-v<version>`. It starts by itself when a merge to main changes
  `agent/` (no `.md`), or by hand. A system whose machine fails or never comes is built once more (macOS on its fallback
  image); the site never waits for it.
- DEL-16 (new): the agent has its own version: `agent/VERSION` holds the major (2), the version is
  `<major>.<n>.0`, `<n>` the commits of main that changed `agent/` (no `.md`) since `agent/VERSION` changed
  (`deploy/version.sh . <commit> agent`). 2 is above every 1.x agent in use, so updates go on as before.
- DEL-01, DEL-06, DEL-08, DEL-10, DEL-11, DEL-13 follow: no "deploy" input any more; the site reaches the server only by
  the server's own build (or `deploy.sh` from the owner's computer); `deploy.sh` keeps the running release's signed
  agent files; the Docker image test moves to the Server part of `pr-checks`.
- The site's version (OPS-17, footer, changelog) does not change.

## Not changing
- `ui-test` (advisory screenshots, owned by the design-system work) and the design system.
- `scripts/ci.sh` still runs every step (DEL-01).
- No new product setting. New files: `agent/VERSION`, `deploy/agent-deploy.sh`, `.github/workflows/agent-release.yml`.
