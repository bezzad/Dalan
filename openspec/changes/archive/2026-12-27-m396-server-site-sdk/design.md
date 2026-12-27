## Context

The pull lock covers the build and the copy of both download folders. A signed agent upload waits for that lock. The selected folder follows `agent/VERSION`.

## Goals / Non-Goals

Keep the site checks, both download doors and the standalone build. No new settings, release jobs or changes to signing.

## Decisions

Pass the current release to the server build only. After the site smoke test, check the selected door before Native AOT. Keep the existing copy of regular files and the fallback deploy.

The site inputs determine which paths can skip a deploy.

- `scripts/publish.sh` publishes Dalan.Host and its project references under `src/`. The host embeds `client/dist`. `client/build.mjs` takes client sources, public files, examples, fonts and `ui/`. Admin embeds `src/Admin/Dalan.Admin/PublicPages/llms.txt`. Staging copies only units and scripts from `deploy/`.
- No OpenSpec content goes into these files. The client test for future offers checks only the existence of named proposals. CI runs that check. Client tests read two guides in `docs/` and the build calls two smoke scripts in `tests/delivery/`. Keep those four files as build inputs.
- `client/history.ts` and `deploy/version.sh` read Git history, file names and the root VERSION. They read no contents under the skipped paths. The footer reads the deployed version from public settings.

## Risks / Trade-offs

The footer and changelog wait for the next site build. Counting from full history preserves OPS-17, including test commits and docs revisions. Compare both sides of renames against the running release so moving a site input into a skipped folder still builds.
