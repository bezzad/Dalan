## Why

A pull request that changes only the site still builds the SDK (the agent, the program `dalan`) when it touches `src/Sites/`: two Native AOT builds and all console tests twice, about 14 minutes on two machines. The contract test they run plays Dalan's server itself and takes nothing from `src/Sites/`. The other way round, the `build` job compiles the whole solution for every change. And a few files that parts share start no part, or not every part that uses them.

## What Changes

- A change under `src/Sites/` is Server only. Its side of the tunnel stays tested: `Dalan.Sites.Tests` runs the agent's code against the real server.
- The `build` job compiles only the .NET test projects that run, with what they use: a client change compiles no agent, an agent change no Relay, Identity, Admin or Telegram tests, a server change no console.
- `tests/console/` and `tests/contract/` start only the agent's jobs; `tests/client-e2e/` only the browser tests; the .NET test helpers only the .NET tests.
- Shared files run every part that uses them: `global.json` and `Directory.*` also the agent; `ui/` also `Dalan.Sites.Tests` (the gate pages embed it); the smoke tests and `sign-agent.sh` the part they test; `scripts/ci-scope.sh` every part; the console's page also the browser tests.
- The site's guide quotes messages of the console: the always part checks that the contract test and the guide have the same ones, so a client change cannot break it unseen.
- `ui-test` starts for the gate pages, not for each file of the sites service; `console-build` not for the bridge test's own files.

Not in this change: the agent release, its triggers, signing and secrets; the server's own build; `server-setup`.

## Capabilities

### New Capabilities

### Modified Capabilities

- `delivery`: DEL-14, DEL-22.

## Impact

`scripts/ci-scope.sh`, `.github/workflows/pr-checks.yml`, `ui-test.yml`, `console-build.yml`, `tests/delivery/ci_workflow_test.sh`, docs.
