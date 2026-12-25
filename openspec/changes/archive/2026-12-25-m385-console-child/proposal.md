## Why

The console will become a program of its own (approved plan, step 1). Today it is a thread inside `dalan run`: both share memory, the proof (CON-85) and one life, so neither can be replaced alone. First the two must talk only through a small written contract, still from the same file, so the contract is proved on every user with no new download.

`Api.Serve` also empties the console's `runtime/` folder before it takes the port, so a second console that finds the port taken has already deleted the live one's files.

## What Changes

- `dalan run` starts itself as `console start --tunnel` and speaks contract v1 with it: the first stdin line, stdout events, headers, exit codes (AGT-38, CON-468; `docs/CONSOLE-CONTRACT.md`).
- `dalan console setup` prepares the console with `console prepare --json`.
- The proof is a new one for each start of the console, goes only through its stdin, and its header is `X-Tunnel-Proof` (CON-85).
- `dalan` sends a request to the console only between `ready` and `stopped`.
- Restart (CON-35) and a crash end only the console: the other sites stay online (AGT-39).
- The console takes its port first, then empties `runtime/` (CON-469).
- A black-box contract test runs on every system the agent release builds and runs (DEL-22).

Not in this change: a file or a version of its own for the console, its download, its launcher.

## Capabilities

### New Capabilities

### Modified Capabilities

- `agent`: AGT-20 (one more reserved header), AGT-38, AGT-39.
- `console`: CON-29, CON-35, CON-85, CON-468, CON-469.
- `delivery`: DEL-14 (parts), DEL-22.

## Impact

`agent/Dalan.Agent` (`ConsoleProgram.cs` new, `Program.cs`, `ConsoleSetup.cs`, `TunnelClient.cs`, `Console/Tunnel.cs` new, `Console/{Api,Auth,Http,Program}.cs`), `tests/contract`, CI. No server change, no change of the page. A user's accounts, sessions, passkeys, address and cookie stay: same store, same port, same site.
