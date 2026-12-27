# Dalan

Relay platform hosted in Iran. A bot or web app on a home computer (no public IP) makes only outbound long-polling calls to Dalan; users talk to Dalan; Dalan passes messages between them. Site `dalanet.ir`, Bot API `api.dalanet.ir`.

Read first:
- `docs/DESIGN.md`: what we build and why (product). Source of truth for scope.
- `docs/ARCHITECTURE.md`: services, communication, data, scale, decisions log.
- `docs/TESTING.md`: rule IDs, test-first workflow, test kinds.
- `docs/SERVER.md`: Iran server setup, deploy, backup, shutdown drill.
- `docs/CONSOLE.md`: `dalan console` (the web console for Claude Code): user guide, commands, security, endpoints.
- `docs/PAGES.md`: every page of the web app, its address, its file and who sees it. Read it before touching a screen.
- `openspec/specs/`: current rules. `openspec/changes/`: work in progress, one change per milestone.

## UI changes

@docs/UI.md

For the embedded agent console, use [docs/CONSOLE-UI.md](docs/CONSOLE-UI.md).

All product UI changes must follow the imported design system. Before editing, identify the affected surfaces and reuse their documented production components, shared tokens and control styles. Add reusable variants to the canonical sources and document them in `docs/UI.md`. Record the reused primitives and verification in the PR. Document any necessary exception against the applicable rule for review.

From the Dalan checkout, use `/context all` in Claude Code and check **Memory files** to confirm that `CLAUDE.md` and its UI guide loaded.

The advisory `ui-test` workflow starts by itself on UI pull requests and captures the affected UI areas in Chromium. Its `area` input is only for recovery, never a required step.

## Commands

```bash
(cd client && npm ci && npm run check && npm run build && npm test)   # client first: the server embeds client/dist
dotnet build Dalan.slnx -c Release          # needs .NET SDK 11 (global.json)
dotnet test -c Release                      # all .NET tests; needs Docker, or DALAN_TEST_POSTGRES=<connection string>
docker compose up -d                        # local PostgreSQL for the next line
dotnet run --project src/Dalan.Host         # run the server; open http://localhost:5000 (development login is on; SMS codes go to the log)
node scripts/demo-bot.mjs 1                 # a small bot to chat with; see the top of the file
bash tests/delivery/agent_smoke_test.sh out # the site agent as one Native AOT file (needs clang); then:
out/dalan login <key> --server http://localhost:5000 && out/dalan http 3000 --name mysite   # open http://mysite.localhost:5000
tests/console/run                           # black-box tests of `dalan console` (as a normal user, not root)
node client/public/dalan.mjs                # the builder CLI (needs DALAN_URL and DALAN_KEY); /llms.txt explains it
bash scripts/ci.sh                          # the gate (DEL-01) = every part of pr-checks.yml; on GitHub pr-checks starts by itself for each PR (rule 11)
bash scripts/pr-merge.sh <pr>               # merge only when pr-checks of the PR's head commit is green (DEL-17)
bash scripts/check-rules.sh                 # every spec rule ID has a test
bash tests/deploy/deploy_test.sh            # deploy script tests (also setup_test, backup_test, drill_test, pull_deploy_test)
bash tests/proxy/caddy_test.sh              # needs caddy on PATH
bash scripts/publish.sh out                 # builds the client, then the self-contained linux-x64 release
node scripts/vapid-keys.mjs                 # a key pair for Web Push (server environment)
npx --yes @fission-ai/openspec@2.1.0 validate --all --strict   # the CI version; a hook runs it before each git push that changes openspec/ (.claude/settings.json)
```

## Layout

```
src/Dalan.Host/                    the one process; wires services; /health, /ready; serves the embedded client; real client address; per-address rate limit
src/<Service>/Dalan.<Service>      Identity, Relay (core), Notification, Admin, Sites (Layer 2)
src/<Service>/Dalan.<Service>.Contracts   the only thing other services may reference
src/Plugins/Dalan.Telegram         Telegram adapter plugin (no data, no domain)
agent/Dalan.Agent                  the site agent on the home computer: Native AOT, no package, no Dalan project
tests/                             one project or script folder per area
client/                            PWA, plain TypeScript, no framework, no bundler; src, public, tests; built into dist
deploy/                            deploy.sh, server setup (install.sh, setup.sh), units, Caddyfile, backup and restore, shutdown drill; docs/SERVER.md
compose.yaml                       PostgreSQL for local work only
openspec/                          specs and changes
```

## Rules

1. KISS, YAGNI, Clean Code. Smallest thing that works. Feature folders inside a service; no Repository or Mediator layers.
2. Services reference only other services' `.Contracts`. Relay never mentions Telegram. Only the host references implementations and plugins. Architecture tests enforce this.
3. Sync calls through contracts; async through the PostgreSQL outbox. One schema per service, no cross-schema joins.
4. Every limit, expiry, size and domain is configuration the admin can change. Never hard-code. Starting values: `docs/DESIGN.md` section 18; use them as defaults without asking (owner, 2026-11-16) and list every new setting in the milestone summary.
5. A bot never receives a user's phone number.
6. Production: one self-contained binary under systemd, built by the server itself from main (`dalan-pull.timer`, OPS-16). Only as a fallback: a deploy over SSH from the owner's PC or from a CI run started by hand. No Docker on the Iran server (Docker is fine locally).
7. The running product loads nothing from a foreign host: the server, every page of the site and the gate pages make no request to one (no CDN fonts, scripts or analytics). A program a person installs on their own computer is not part of the running product: `dalan run` gets the console from the signed releases of `github.com/bezzad/console`, on that computer only, and only for a person who uses the console (AGT-42; off by default, AGT-45). `dalan` itself still comes only from Dalan (AGT-10, AGT-26, AGT-29).
8. Security from day one: slow password hashing, hashed bot tokens, rate limits on every public endpoint, proof of work before each SMS, audit log.
9. Spec first: change the rule in an OpenSpec change, owner reviews, write the failing test (tag it with the rule ID), then the code. Archive the change when the milestone is done.
10. Always use the latest stable version of every tool and package; check the real version, do not trust memory.
11. Never build or test on the owner's PC: it overloads it (owner, 2026-11-24). Push the branch and open a PR to main: `pr-checks` starts by itself (DEL-01) and runs only the parts the branch changes (DEL-14): a change of only the site builds no agent, and the other way round. Wait for its **Result** job (DEL-17). A newer commit cancels the older run, so push coherent commits, not one per small edit. Never start `pr-checks` by hand in normal work and never ask the owner to. If it fails, fix and push: it runs again by itself. Merge only with `scripts/pr-merge.sh <pr>`: it merges only when the latest `pr-checks` run of the head commit finished green and pins the merge to that commit; failed, cancelled, skipped, missing or unfinished means no merge. When CI is green, do a final code review of the whole diff and merge it yourself. After a merge the server builds the site itself; when the merge changed `agent/`, `agent-release` starts by itself (DEL-15): check it ends green. Never run a release by hand for a site change. UI guardrail (owner, 2026-12-04): GitHub never blocks a merge or release (no branch protection). Read the `ui-test` run of the PR too: it runs in parallel and is advisory, but you decide. If the design-system tests fail, or `ui-test` shows a real problem (layout, RTL, contrast), do not merge or release; fix and push. If it is only noise, say why in the PR first.
12. Keep docs short and current.
13. Legal duty: the real IP address, port and time of every user and bot are recorded (`admin.access_log`) to answer cyber police (FATA) complaints. Never read `X-Forwarded-For` yourself: use `HttpContext.Connection` (the host makes it real, only from `Dalan:TrustedProxies`). Every door that knows its caller calls `IAccessLog`; every sent SMS or email code is recorded with its phone number or email. A new proxy or load balancer goes into `Dalan:TrustedProxies`. Rules `SEC-10`, `SEC-11`, `ADM-01` to `ADM-04`, `ADM-16`; `docs/ARCHITECTURE.md` section 11.
14. No bare text links in product UI. Use the link and button variants in `docs/UI.md` (CLI-170, CLI-171, CON-48). Reuse the client or embedded console helper for the surface. The client link tests cover the website, console and gate pages.
15. Automation first (owner, 2026-12-05, DEL-19): no routine CI/CD step may need the owner. Never ask them to run `gh`, press "Run workflow" or start a test. Checks of a PR, the site deploy, the agent release and the server setup start by themselves; "Run workflow" is only for recovery. A new workflow must have an automatic trigger (only `server-move` runs by hand); `tests/delivery/ci_workflow_test.sh` fails otherwise. Do the whole cycle yourself: branch, PR, wait for checks, fix by pushing, review, merge.

## Working with the owner

- Senior .NET developer who mostly reviews. Not a native English speaker: short, simple English.
- Show a short plan before each milestone and wait for OK. Ask one question at a time. Do not guess on anything hard to undo. If you disagree with the design, say so with the reason before building.
