# Proposal

## Why

The console confirms a private bot's passkey, but Dalan redirects the old bot address to the dashboard and drops the one-time code before the page can save the switch.

## What Changes

Send a settings check straight to the bot's dashboard page. Also handle checks already started with the old bot address. Cover both returns, reload, cancellation and failure in regression tests.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `relay` (REL-72) specifies the dashboard return path for settings.
- `client` (CLI-187) specifies the saved state after a return and reload.

## Impact

Relay chooses the return path. The client keeps the code across the old bot redirect. No new settings, UI or data migration.
