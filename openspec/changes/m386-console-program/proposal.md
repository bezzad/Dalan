## Why

Step 1 of the approved plan ends with a console that needs nothing of Dalan's code, so that it can move to a repository of its own. After m385 the two are two processes with a written contract, but still one program: the agent calls the console's classes in four files, and the console has no launcher, no update and no login of its own.

## What Changes

- `agent/Dalan.Console` builds the program `console` with Native AOT for the six systems (CON-470). The code of the console stays in `agent/Dalan.Agent/Console`; the new project compiles it alone, with its own launcher (CON-472) and its own signed update (CON-473).
- A login for use without Dalan: `console open` makes a link that works once, for 60 seconds, on this computer only (CON-471).
- `dalan` keeps the console inside. It names it in one file, `ConsoleEntry.cs`; an architecture test keeps it so (ARC-07).
- The console has its own copy of `tokens.css` and `controls.css`.
- CI builds the separate console and runs the contract test and all of `tests/console` with it; a build of its own covers the other systems (DEL-23).
- CI refuses a change of the console's code in this repository, with a way to lift that for an urgent fix (DEL-24, in the last pull request of this change).

The update is off for everybody: the program has no public key until the console's own repository exists. Users see no change: the page, texts, folders, `DALAN_CONSOLE_*`, browser keys and the store's version stay.

## Capabilities

### New Capabilities

### Modified Capabilities

- `architecture`: ARC-07.
- `console`: CON-01, CON-80, CON-470, CON-471, CON-472, CON-473.
- `delivery`: DEL-10, DEL-14, DEL-22, DEL-23, DEL-24.

## Impact

`agent/Dalan.Agent` (`ConsoleEntry.cs` new, `Program.cs`, `ConsoleUpdate.cs`, `ConsoleProof.cs`), `agent/Dalan.Agent/Console` (login, contract, own styles), `agent/Dalan.Console` (new), tests, CI. No server change.
