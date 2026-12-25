## Why

The console now has a repository and signed releases of its own (`bezzad/console`), but every installed `dalan` still runs the console inside its own file. They cannot jump to a `dalan` with no console: where GitHub is closed the console would be gone. The approved plan (step 6 of the console split) puts a bridge between: a full 2.x `dalan` that brings the console from outside, changes to it only when it is checked and healthy, and goes back by itself when it is not.

## What Changes

- The bridge gets the console from the releases of `github.com/bezzad/console`: signature (the key in use or the spare), full and higher version, contract, SHA-256, then the file says its version (AGT-42).
- When the console is idle, `dalan` copies `store`, `key` and `audit.sealed` and runs the outside console by contract v1 on the same port and settings. No `ready` in 60 s, or it keeps crashing: the inside console again (AGT-43).
- With a healthy outside console, or with no console site, the bridge looks at the v3 door for the slim `dalan` (AGT-44). That door is empty now.
- One switch, `console_outside`, **off** in this release: nothing is downloaded and nothing changes. `dalan console outside [on|off]` is the switch of one computer and says what runs (AGT-45).
- A test goes from the real 2.217.0 over the bridge to the released console on every system whose file runs in CI (DEL-27).

Not in this change: turning it on for everyone (its own release, after a trial), a 3.x file, removing the console from this repository, any change of the console's code or of its `store` version.

## Capabilities

### New Capabilities

### Modified Capabilities

- `agent`: AGT-42 to AGT-45.
- `delivery`: DEL-09, DEL-10 (what they say of GitHub and of the CI machines), DEL-27.

## Impact

`agent/Dalan.Agent` (`ConsoleReleases.cs`, `ConsoleBridge.cs` new; `ConsoleProgram.cs`, `ConsoleEntry.cs`, `Program.cs`, `Updater.cs`, `Protocol.cs`, `ReleaseManifest.cs`), `tests/contract`, workflow `bridge-test`, docs. No server change. New settings in `dalan.json`, all optional: `console_outside`, `console_outside_options`.
