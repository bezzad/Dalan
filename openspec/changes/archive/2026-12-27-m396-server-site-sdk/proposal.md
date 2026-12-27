## Why

The server compiles a Linux agent that the signed download replaces. SDK merges with specs, docs or tests can also rebuild and restart the site.

## What Changes

- Reuse the running release's signed downloads. Build Linux for a door without a signed release and for the standalone fallback.
- Skip site builds for changes outside the site inputs. Keep the full history for the next site version and changelog.

## Capabilities

### New Capabilities

### Modified Capabilities

- `operations` — OPS-29 covers the server's build decision.
- `delivery` — DEL-25 covers the Linux build for each download door.

## Impact

`deploy/pull-deploy.sh`, `scripts/build-release.sh`, the pull deploy tests and the server guide. No change to signing, agent release or GitHub checks.
