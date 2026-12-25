## Why

Reading the code for the console split (task 1) showed two weak points of the console's own lock:

- On Linux any program of the same OS user gets in without the agent's proof, by writing `X-Forwarded-Host` (`Console/Auth.cs`).
- The agent connects to `localhost`, but the console listens on 127.0.0.1. Where `localhost` is `::1` first, another user's program on `[::1]:8792` gets the request, the owner's cookie and the proof (`LocalForwarder.cs`).

The console also learns late that the passkey was turned off: it asks the public address once a minute, and with no answer it keeps the last pass for ten minutes.

## What Changes

- The agent's proof is needed on every system; the Linux exception goes (CON-85).
- A request must carry `X-Dalan-Auth-Time`, which Dalan sets only on a passkey visit (SITE-37). After `dalan passkey off` the very next request gets 401 (CON-467).
- The agent connects to exactly 127.0.0.1 for the console site; every other site stays on `localhost` (AGT-37).
- **Accepted change**: `dalan console serve` in its own process no longer works with `auth dalan`; `dalan console setup` replaces it. `serve` with `auth proxy` stays as it is.

## Capabilities

### New Capabilities

### Modified Capabilities

- `console`: who gets in behind Dalan (CON-26, CON-85, CON-467).
- `agent`: where the console's requests go (AGT-07, AGT-37).

## Impact

`Console/Auth.cs`, `Console/Libc.cs`, `LocalForwarder.cs`, tests, `docs/CONSOLE.md`. No server change, no new setting. One new refusal reason in the 401 answer.
