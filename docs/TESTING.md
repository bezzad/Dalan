# Dalan — Testing

Dalan carries other people's messages, so tests must be many and exact. The specs say what must be true; the tests prove it.

## 1. Rule IDs

- Every requirement in `openspec/specs/**/spec.md` starts with an ID: `AREA-NN`, for example `OPS-01` or `Q-04`.
- Every scenario of that requirement is at least one test.
- A .NET test names its rule with a trait: `[Trait("Rule", "Q-04")]`. A shell test has a line `# Rule: DEL-04`. A client test has `// Rule: CLI-04` and the ID in the test name.
- `scripts/check-rules.sh` fails CI when an ID has no test (rule `DEL-02`). A change that is only a plan has the line `Status: plan only` in its `proposal.md`: its rules are skipped until the work starts and the line is removed.

Areas: `OPS` operations, `ARC` architecture, `DEL` delivery, `Q` bot queue, `REL` relay, `AUTH` identity, `TG` Telegram adapter, `NTF` notification, `ADM` admin, `SEC` security, `LIVE` live updates, `CLI` client, `SITE` sites, `AGT` agent.

## 2. Workflow (test first)

1. Write or change the rule in an OpenSpec change (`openspec/changes/<milestone>/specs`). The owner reviews it.
2. Write the test for each scenario. Run it; it must fail.
3. Write the smallest code that makes it pass.
4. When the milestone is done, archive the change so `openspec/specs` holds the current truth.

## 3. Test kinds

| Kind | Tool | What |
|---|---|---|
| Unit | xUnit v3 | Pure rules: queue expiry, "latest command wins", token hashing, limits |
| Fakes | `tests/Shared/Fakes.cs` | The SMS provider is a fake that keeps what was "sent"; the log is collected so a test can read it. The SMS.ir sender is tested against a fake HTTP handler (in `Dalan.Host.Tests`) |
| Integration | xUnit v3 + `WebApplicationFactory` + real PostgreSQL (Testcontainers) | HTTP endpoints, database, outbox. Never an in-memory database fake; `jsonb` and locking must be real. Each test gets a new database (`tests/Shared`), a copy of one template the server migrated once (`NewEmptyDatabaseAsync` for the tests of the migrations themselves). Without Docker, set `DALAN_TEST_POSTGRES` to the connection string of a server where the tests may create databases |
| Contract | xUnit v3 + JSON files + the `Telegram.Bot` package | Telegram adapter answers compared with saved examples of the pinned Bot API version (`tests/Dalan.Telegram.Tests/Examples`); one test drives the real `Telegram.Bot` client against the test server |
| Architecture | xUnit v3 + reflection on assemblies | Dependency rules `ARC-*` |
| Client | Node test runner (`node --test`), TypeScript run directly, no test package | Pure client logic: message list, sync, reply buttons, reconnect wait, languages; a scan of the built files for foreign hosts. |
| Shell | bash | Deploy, server setup, backup, restore and drill scripts with fake system commands and a fake server folder |
| Browser | Playwright and the production client build | Functional Chromium suite in CI. The advisory `ui-test` workflow compares representative screenshots of affected areas in Chromium. It uses English light on desktop and Persian dark on mobile. Artifacts include layout metadata and a comparison report and expire after seven days. |
| Load | chosen when the first load test is written | Target in `docs/ARCHITECTURE.md` section 8; run before each release to the Iran server, not on every push |

The visual workflow runs on PRs that touch UI paths. Feature files select their own examples, and shared client or token changes select a small set of representative screens. It compares the PR head with its merge base. For a dashboard-only change in shared CSS, use **Actions → ui-test → Run workflow → dashboard**. That mode captures three screens, six before and six after. The full browser matrix recorded in UI-AUDIT is historical evidence for the design system migration.

The Relay and Telegram `SvgIconTests` send SVG text and shared keys to the test server. They cover edits, callbacks, UTF-8 byte limits and the JSON that older bots read. Relay uses a local Lucide file for REL-88. `MessagePageTests` checks history page boundaries, Brotli and gzip size and the uncompressed live stream (REL-86, REL-87).

The older named button icon tests need Ubuntu's `librsvg2-bin`. They run the command from `deploy/dalan-icon@.service` behind a temporary socket and inspect the resulting pixels. The timeout and invalid response tests use a fake converter. The deploy tests check the unit settings everywhere. On the temporary GitHub runner, `tests/deploy/icon_unit_test.sh` also exercises the real socket and systemd limits (SEC-18).

## 4. Rules for writing tests

- One behavior per test. Name: `RuleId_what_happens`, for example `Q04_latest_command_replaces_older_from_same_user`.
- Time is injected (`TimeProvider`), never `Thread.Sleep` or real waiting for expiry.
- No test talks to a foreign host.
- A flaky test is a bug: fix it or delete it, never retry it in the gate.

## 5. Commands

The gate is `scripts/ci.sh` on the owner's computer (rule `DEL-01`): it runs every step of `.github/workflows/pr-checks.yml`, prints PASS or FAIL for each, and stops at the first failure. GitHub's `pr-checks` starts by itself when a pull request to main is opened, reopened or gets a new commit; a newer commit cancels the older run of the same pull request (DEL-01, DEL-19). "Run workflow" is only for recovery. It runs only the parts the branch changes (DEL-14, `scripts/ci-scope.sh`):

| Part | Files | Runs |
|---|---|---|
| Site: Web | `client/`, `ui/`, `VERSION` | client check, build and tests, browser tests, `Dalan.Host.Tests` (for `ui/` also `Dalan.Sites.Tests`: the gate pages embed it) |
| Site: Server | `src/`, `Dalan.slnx`, `Dockerfile`, `scripts/publish.sh` | every .NET test but `Dalan.Console.Tests` (5 machines), release smoke test, browser tests, Docker image |
| SDK: Agent | `agent/`, `tests/console/`, `tests/contract/` (not `bridge.*`) | linux-x64 agent, `dalan console` tests, the contract test; the same with the separate `console` (CON-470); for `agent/` also `Dalan.Sites.Tests`, `Dalan.Console.Tests`, `Dalan.Architecture.Tests` |
| Both | `global.json`, `Directory.*` | Server, Agent and every .NET test |
| Only tests | `tests/Dalan.*.Tests/`, `tests/client-e2e/` | that .NET test project (Relay also Telegram), or the browser tests |
| Specs and scripts | always | OpenSpec, rule check, delivery and deploy script tests, proxy test (and the client tests when nothing is built) |

A change of only the site starts no job of the SDK, and the other way round. The `build` job compiles only the .NET test projects that run, each with what it uses. `Dalan.Sites.Tests` is in both parts on purpose: it runs the agent's code (compiled as usual, no Native AOT) against the real server, so it finds a break of the tunnel from either side. A change of `pr-checks.yml` or `scripts/ci-scope.sh` runs every part.

Docs, `deploy/`, other scripts and other workflows add no part; any other file runs every part. Read only the last job, **Result** (DEL-17): it is green when every part that ran passed. Merge with `scripts/pr-merge.sh <pr>`: it merges only when the latest `pr-checks` run of the head commit finished green. The advisory `ui-test` workflow is separate and does not block a merge.

The agent for every system is built only by `agent-release` (DEL-15): it starts by itself when a merge to main changes `agent/` (not `.md`), builds the six files each on its own system (macOS arm64 on an Intel Mac, which checks its CPU but cannot run it: GitHub's arm64 Macs often give no machine, DEL-21), builds a failed or stuck one once more (macOS on `macos-15-intel`), runs the contract test of `dalan` and the console on each system that can run its file (DEL-22), signs them and puts them in the server's agent folder, and tags `agent-vX.Y.0`. Its version is its own (DEL-16): `agent/VERSION` (2) and the number of merges that changed the agent. The site's version (`v1.N.M`) does not wait for it.

`agent-keep` (DEL-26) starts by itself after each `agent-release` and keeps the files of the bridge version (a commit with `agent/BRIDGE`) in a GitHub Release; for any other version it ends at once.

`console-build` (DEL-23) builds the separate `console` for the six systems and runs the contract test with it, by itself for a pull request that changes the console or the contract. It keeps no file.

`bridge-test` (DEL-27) starts by itself for a pull request that changes `agent/Dalan.Agent/*.cs` or `tests/contract/`: `tests/contract/bridge.sh <dalan 2.217.0> <dalan> <release folder>` goes from the real 2.217.0 over the new `dalan` to the newest released console of `bezzad/console` and back, on the five systems whose file runs in CI (not macOS arm64). It is not part of **Result**: read it before a merge that changes the agent.

The console's code is frozen in this repository (DEL-24): `pr-checks` fails when a pull request changes it. An urgent fix lifts that with a line `Console-Unfreeze: <why>` in a commit message; see `docs/CONSOLE.md`, "The freeze".

CI in a private repository (DEL-10, m99): minutes cost money. GitHub Free gives $12 a month, which is 2,000 Linux minutes; a Mac minute costs about 10 Linux minutes, a Windows minute about 2, an ARM Linux minute a bit less than 1, and each job is rounded up to whole minutes. So `pr-checks` is Linux only: about 10 billed minutes for a client change, about 35 for a server change (tests on five machines), about 3 for a change of only docs. Only `agent-release` uses Mac, Windows and ARM machines (about 35 Linux minutes), and only after a merge that changes the agent. The tests artifact (about 200 MB) is deleted at the end of each run; an agent release keeps its files 3 days (GitHub Free stores 500 MB).

`tests/delivery/ci_workflow_test.sh` fails when the two differ, so a new test script or test project goes into both.

Tools it needs (it fails by name when one is missing): the .NET SDK of `global.json`, Node of the major version in `pr-checks.yml` with npm, `clang` and `zlib1g-dev` (`sudo apt install clang zlib1g-dev`), `caddy` (the version `CADDY_VERSION` in `pr-checks.yml`), and Docker or `DALAN_TEST_POSTGRES`. Without Docker only the image test is skipped.

The test PostgreSQL keeps its data in memory (tmpfs, no `fsync`): on a busy disk the tests were slow and Docker could not stop the containers. The servers build their minimal API endpoints at compile time (`EnableRequestDelegateGenerator`, `src/Directory.Build.props`): building them by reflection cost about 1 s of CPU at each start, so each test. `docker info` must reach the engine: on a computer with Docker Desktop installed but not running, `docker context use default`.

With `DALAN_TEST_POSTGRES` (one shared server, no Docker) `ci.sh` runs the test projects one at a time. Each test leaves a database `dalan_test_<id>` there; drop them now and then.

```bash
bash scripts/ci.sh               # everything, before each merge
(cd client && npm ci && npm run build && npm test)  # client; the server build needs client/dist
dotnet test                      # all .NET tests (needs Docker, or DALAN_TEST_POSTGRES)
bash tests/deploy/deploy_test.sh # deploy script tests; also setup_test, backup_test, drill_test, pull_deploy_test, wildcard_cert_test
bash scripts/check-rules.sh      # every rule has a test
openspec validate --all --strict # specs are well formed
```
