# Dalan — Testing

Dalan carries other people's messages, so tests must be many and exact. The specs say what must be true; the tests prove it.

## 1. Rule IDs

- Every requirement in `openspec/specs/**/spec.md` starts with an ID: `AREA-NN`, for example `OPS-01` or `Q-04`.
- Every scenario of that requirement is at least one test.
- A .NET test names its rule with a trait: `[Trait("Rule", "Q-04")]`. A shell test has a line `# Rule: DEL-04`. A client test has `// Rule: CLI-04` and the ID in the test name.
- `scripts/check-rules.sh` fails CI when an ID has no test (rule `DEL-02`).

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
| Integration | xUnit v3 + `WebApplicationFactory` + real PostgreSQL (Testcontainers) | HTTP endpoints, database, outbox. Never an in-memory database fake; `jsonb` and locking must be real. Each test gets a new database (`tests/Shared`). Without Docker, set `DALAN_TEST_POSTGRES` to the connection string of a server where the tests may create databases |
| Contract | xUnit v3 + JSON files + the `Telegram.Bot` package | Telegram adapter answers compared with saved examples of the pinned Bot API version (`tests/Dalan.Telegram.Tests/Examples`); one test drives the real `Telegram.Bot` client against the test server |
| Architecture | xUnit v3 + reflection on assemblies | Dependency rules `ARC-*` |
| Client | Node test runner (`node --test`), TypeScript run directly, no test package | Pure client logic: message list, sync, reply buttons, reconnect wait, languages; a scan of the built files for foreign hosts. |
| Shell | bash | Deploy, server setup, backup, restore and drill scripts with fake system commands and a fake server folder |
| Browser | Playwright and the production client build | Functional Chromium and WebKit suites in CI. The advisory `ui-test` workflow compares representative screenshots of affected areas in Chromium. It uses English light on desktop and Persian dark on mobile. Artifacts include layout metadata and a comparison report and expire after seven days. |
| Load | chosen when the first load test is written | Target in `docs/ARCHITECTURE.md` section 8; run before each release to the Iran server, not on every push |

The visual workflow runs on PRs that touch UI paths. Feature files select their own examples, and shared client or token changes select a small set of representative screens. It compares the PR head with its merge base. For a dashboard-only change in shared CSS, use **Actions → ui-test → Run workflow → dashboard**. That mode captures three screens, six before and six after. The full browser matrix recorded in UI-AUDIT is historical evidence for the design system migration.

## 4. Rules for writing tests

- One behavior per test. Name: `RuleId_what_happens`, for example `Q04_latest_command_replaces_older_from_same_user`.
- Time is injected (`TimeProvider`), never `Thread.Sleep` or real waiting for expiry.
- No test talks to a foreign host.
- A flaky test is a bug: fix it or delete it, never retry it in the gate.

## 5. Commands

The gate is `scripts/ci.sh` on the owner's computer (rule `DEL-01`): it runs every step of `.github/workflows/ci.yml`, prints PASS or FAIL for each, and stops at the first failure. GitHub CI runs only by hand, once for each pull request (`gh api -X POST repos/bezzad/Dalan/actions/workflows/ci.yml/dispatches -f ref=<branch>`).

CI in a private repository (DEL-10, m99): minutes cost money. GitHub Free gives $12 a month, which is 2,000 Linux minutes; a Mac minute costs about 10 Linux minutes, a Windows minute about 2, an ARM Linux minute a bit less than 1, and each job is rounded up to whole minutes. So a normal run is Linux only: about 30 minutes for a code change (build 3, tests 20 on three machines, browser tests 4, checks 2), about 3 for a change of only docs (`openspec/`, `docs/`, `*.md`: checks and client tests). A release (input `deploy`) also builds the agent on Mac, Windows and ARM (about 35 Linux minutes more) and deploys; run one after a change in `agent/`, or about once a week. At 2 to 3 pull requests a day, half of them docs only (archives), that is about 1,300 to 1,900 minutes a month with four releases; a CI run again after a fix adds to it. The tests artifact (about 200 MB) is deleted at the end of each run, and only a release keeps the release files (GitHub Free stores 500 MB).

`tests/delivery/ci_workflow_test.sh` fails when the two differ, so a new test script or test project goes into both.

Tools it needs (it fails by name when one is missing): the .NET SDK of `global.json`, Node of the major version in `ci.yml` with npm, `clang` and `zlib1g-dev` (`sudo apt install clang zlib1g-dev`), `caddy` (the version `CADDY_VERSION` in `ci.yml`), and Docker or `DALAN_TEST_POSTGRES`. Without Docker only the image test is skipped.

The test PostgreSQL keeps its data in memory (tmpfs, no `fsync`): on a busy disk the tests were slow and Docker could not stop the containers. `docker info` must reach the engine: on a computer with Docker Desktop installed but not running, `docker context use default`.

With `DALAN_TEST_POSTGRES` (one shared server, no Docker) `ci.sh` runs the test projects one at a time. Each test leaves a database `dalan_test_<id>` there; drop them now and then.

```bash
bash scripts/ci.sh               # everything, before each merge
(cd client && npm ci && npm run build && npm test)  # client; the server build needs client/dist
dotnet test                      # all .NET tests (needs Docker, or DALAN_TEST_POSTGRES)
bash tests/deploy/deploy_test.sh # deploy script tests; also setup_test, backup_test, drill_test, pull_deploy_test, wildcard_cert_test
bash scripts/check-rules.sh      # every rule has a test
openspec validate --all --strict # specs are well formed
```
