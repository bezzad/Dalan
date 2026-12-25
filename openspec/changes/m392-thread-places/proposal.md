## Why

A PR notice sent directly to a waiting chat can run two workers on the last place.

## What Changes

Return the notice through the existing queue and tell workers to yield while waiting for CI, a merge, server build or release.

## Capabilities

### Modified Capabilities

- `console` (CON-404, CON-479)

## Impact

Thread scheduling, PR watch and fake console tests. No new setting or screen.
