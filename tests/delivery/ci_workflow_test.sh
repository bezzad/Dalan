#!/usr/bin/env bash
# Rule: DEL-01
# Rule: DEL-06
# Rule: DEL-08
# Rule: DEL-10
# Rule: DEL-11
# Rule: DEL-12
# Rule: DEL-13
# Rule: DEL-14
# Rule: DEL-17
# Rule: DEL-18
# Rule: DEL-19
# Rule: DEL-20
# Rule: DEL-21
# Rule: DEL-22
# Rule: DEL-23
# Rule: DEL-27
# The gate is scripts/ci.sh on the owner's computer; the GitHub workflow runs the same steps by itself for each pull request.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
ci="$root/.github/workflows/pr-checks.yml"
release="$root/.github/workflows/agent-release.yml"
systems="$root/.github/agent-systems.json"
scope="$root/scripts/ci-scope.sh"
local_ci="$root/scripts/ci.sh"
fail() { echo "FAIL: $*"; exit 1; }
tmp_both=$(mktemp); trap 'rm -f "$tmp_both"' EXIT

[ -f "$local_ci" ] || fail "scripts/ci.sh is missing"
# The steps both must run, word for word.
for gate in 'npm ci' 'npm run check' 'npm run build' 'npm test' \
            'openspec@2.1.0 validate --all --strict' 'docker build'; do
  grep -qF "$gate" "$ci" || fail "the workflow does not run: $gate"
  grep -qF "$gate" "$local_ci" || fail "scripts/ci.sh does not run: $gate"
done
# Every script either one runs, the other runs too; every test script in tests/ is in both.
scripts() { grep -oE '(tests|scripts)/[A-Za-z0-9_./-]+\.sh' "$1" | sort -u; }
both="$tmp_both"; cat "$ci" "$release" > "$both"
[ "$(scripts "$both")" = "$(scripts "$local_ci")" ] ||
  fail "the workflows and scripts/ci.sh run different scripts: $(diff <(scripts "$both") <(scripts "$local_ci") | grep '^[<>]' | tr '\n' ' ')"
for test in "$root"/tests/*/*_test.sh; do
  file="${test#"$root/"}"
  scripts "$local_ci" | grep -qx "$file" || fail "scripts/ci.sh does not run $file"
done
# The test jobs run the groups of scripts/ci-scope.sh, ci.sh runs the solution: a new test project must be in both.
for project in "$root"/tests/Dalan.*.Tests; do
  name=$(basename "$project")
  : | bash "$scope" | grep '^tests=' | grep -qE "[\" ]$name[\" ]" || fail "pr-checks does not test $name"
  grep -qF "tests/$name/$name.csproj" "$root/Dalan.slnx" || fail "Dalan.slnx (scripts/ci.sh) does not test $name"
done
# pr-checks compiles only the test projects that run (DEL-14), ci.sh the solution. So each project of the solution must be a
# test project or used by one, or pr-checks would never compile it.
grep -qF 'dotnet build Dalan.slnx -c Release' "$local_ci" || fail "scripts/ci.sh does not build the solution"
while IFS= read -r project; do
  case "$project" in tests/Dalan.*.Tests/*) continue ;; esac
  git -C "$root" grep -qF "/$(basename "$project")\"" -- 'src/*.csproj' 'tests/Dalan.*.Tests/*.csproj' || fail "no test project uses $project, so pr-checks does not build it"
done < <(sed -nE 's/.*<Project Path="([^"]+)".*/\1/p' "$root/Dalan.slnx")
grep -qF 'dotnet test' "$local_ci" || fail "scripts/ci.sh does not run the .NET tests"
grep -q 'continue-on-error' "$ci" && fail "a CI step may not ignore its failure"
grep -qx 'set -euo pipefail' "$local_ci" || fail "scripts/ci.sh does not stop on errors"
echo "PASS DEL-01 the workflow and scripts/ci.sh run the same gates"

# ci.sh with fake tools: a missing tool fails at once by name; a failing step prints FAIL and stops the run.
tmp=$(mktemp -d); trap 'rm -rf "$tmp" "$tmp_both"' EXIT
mkdir "$tmp/bin"
for tool in bash env dirname date cat grep sed head cut mktemp rm; do ln -s "$(command -v "$tool")" "$tmp/bin/$tool"; done
printf '#!/bin/bash\necho 11.0.100\n' > "$tmp/bin/dotnet"
printf '#!/bin/bash\necho v%s.1.0\n' "$(sed -nE 's/^ *node-version: ([0-9]+).*/\1/p' "$ci" | head -n 1)" > "$tmp/bin/node"
printf '#!/bin/bash\necho "npm $*" >> "%s/npm.log"; exit 1\n' "$tmp" > "$tmp/bin/npm"
for tool in npx clang caddy docker; do printf '#!/bin/bash\nexit 0\n' > "$tmp/bin/$tool"; done
(cd "$tmp/bin" && chmod +x dotnet node npm npx clang caddy docker)
mv "$tmp/bin/caddy" "$tmp/caddy"
out=$(PATH="$tmp/bin" bash "$local_ci" 2>&1) && fail "ci.sh passed without caddy"
grep -q 'caddy' <<< "$out" || fail "ci.sh does not name the missing tool: $out"
[ ! -f "$tmp/npm.log" ] || fail "ci.sh ran a step before it found a missing tool"
mv "$tmp/caddy" "$tmp/bin/caddy"
out=$(PATH="$tmp/bin" bash "$local_ci" 2>&1) && fail "ci.sh passed with a failing step"
grep -q '^FAIL client' <<< "$out" || fail "ci.sh does not say which step failed: $out"
[ "$(cat "$tmp/npm.log")" = "npm ci" ] || fail "ci.sh went on after a failing step: $(cat "$tmp/npm.log")"
echo "PASS DEL-01 scripts/ci.sh fails on a missing tool and stops at the first failing step"

# DEL-01: pr-checks starts by itself for each pull request to main (opened, reopened, a new commit), with no path filter,
# so the Result check is never missing. A newer commit cancels the older run of the same PR. A branch push alone does not
# start it, and it never runs code of a fork with secrets (pull_request_target).
on_block() { awk '/^on:/ { on = 1; next } on && /^[a-z]/ { exit } on' "$1"; }
triggers=$(on_block "$ci")
grep -qxF '  pull_request:' <<< "$triggers" || fail "pr-checks does not start by itself for a pull request"
grep -qxF '    branches: [main]' <<< "$triggers" || fail "pr-checks does not run for pull requests to main"
grep -qxF '    types: [opened, reopened, synchronize]' <<< "$triggers" || fail "pr-checks does not run on open, reopen and new commits"
grep -qE '^    paths' <<< "$triggers" && fail "a path filter on pr-checks leaves a pull request with no Result check"
grep -qE '^  (push|pull_request_target|schedule):' <<< "$triggers" && fail "pr-checks starts on a push, schedule or pull_request_target"
grep -qxF '  group: pr-checks-${{ github.event.pull_request.number || github.ref }}' "$ci" || fail "runs of one PR do not share a concurrency group"
grep -qxF '  cancel-in-progress: true' "$ci" || fail "a new commit does not cancel the old pr-checks run"
echo "PASS DEL-01 pr-checks starts by itself for every pull request revision and cancels the old run"

# pr-checks deploys nothing (DEL-06: the server builds main itself).
grep -qE 'deploy\.sh|secrets\.' "$ci" && fail "pr-checks deploys or reads a secret"
echo "PASS DEL-06 pr-checks deploys nothing; the server builds main"

# DEL-19: automation first. Every routine workflow starts by itself; "Run workflow" is only for recovery.
# Only server-move (a move to a new server, which needs its address) runs by hand.
for wf in "$root"/.github/workflows/*.yml; do
  name=$(basename "$wf" .yml)
  t=$(on_block "$wf")
  if [ "$name" = server-move ]; then
    grep -qE '^  (push|pull_request|schedule):' <<< "$t" && fail "server-move starts by itself"
    continue
  fi
  # agent-keep starts after each agent-release (DEL-26).
  grep -qE '^  (push|pull_request|workflow_run):' <<< "$t" || fail "workflow $name runs only by hand"
done
grep -qE '^  push:' <<< "$(on_block "$release")" || fail "agent-release does not start after a merge"
grep -qE '^  push:' <<< "$(on_block "$root/.github/workflows/server-setup.yml")" || fail "server-setup does not start after a merge"
# No instruction for agents or the owner says to start pr-checks by hand.
for doc in CLAUDE.md AGENTS.md docs/TESTING.md docs/CONSOLE.md docs/SERVER.md docs/ARCHITECTURE.md openspec/specs/delivery/spec.md; do
  [ -f "$root/$doc" ] || continue
  grep -nE 'gh workflow run pr-checks|workflows/pr-checks\.yml/dispatches|pr-checks` runs only by hand|pr-checks` SHALL run only by hand|runs only by hand, once for each pull request' "$root/$doc" &&
    fail "$doc says to start pr-checks by hand"
done
grep -qF 'Automation first' "$root/CLAUDE.md" || fail "CLAUDE.md has no automation-first rule"
grep -qF 'scripts/pr-merge.sh' "$root/CLAUDE.md" || fail "CLAUDE.md does not merge with scripts/pr-merge.sh"
grep -qF 'Automation first' "$root/AGENTS.md" || fail "AGENTS.md has no automation-first rule"
echo "PASS DEL-19 every routine workflow starts by itself; no doc asks for a manual pr-checks run"

# DEL-08 and DEL-12: every agent file the server offers (AGT-10) is built by agent-release, each on its own system.
for file in dalan-linux-x64 dalan-linux-arm64 dalan-windows-x64.exe dalan-windows-arm64.exe dalan-macos-arm64 dalan-macos-x64; do
  jq -e --arg f "$file" 'any(.[]; .file == $f)' "$systems" > /dev/null || fail "agent-release does not build $file"
  grep -qF "\"$file\"" "$root/src/Sites/Dalan.Sites/Downloads/AgentDownloads.cs" || fail "the server does not offer $file"
done
[ "$(jq -r '.[] | select(.rid == "win-arm64") | .os' "$systems")" = windows-11-arm ] || fail "dalan-windows-arm64.exe is not built on ARM64 Windows"
[ "$(jq -r '.[] | select(.rid == "linux-arm64") | .os' "$systems")" = ubuntu-24.04-arm ] || fail "dalan-linux-arm64 is not built on ARM64 Linux"
[ "$(jq -r '.[] | select(.rid == "osx-x64") | .os' "$systems")" = macos-26-intel ] || fail "dalan-macos-x64 is not built on an Intel Mac"
grep -qF 'include: ${{ fromJSON(needs.plan.outputs.systems) }}' "$release" || fail "agent-release does not build the systems of agent-systems.json"
grep -qF '"AgentFolder": "agent"' "$root/src/Dalan.Host/appsettings.json" || fail "Sites:AgentFolder is not the release's agent folder"
echo "PASS DEL-08 the agent for every system is built by agent-release"

# DEL-11: the agent release signs the files with the repository secret, in one step.
grep -qF 'AGENT_SIGNING_KEY: ${{ secrets.AGENT_SIGNING_KEY }}' "$release" || fail "agent-release does not get the signing key"
grep -qF 'bash scripts/sign-agent.sh agent "$VERSION"' "$release" || fail "agent-release does not sign the agent files"
[ "$(cat "$root"/.github/workflows/*.yml | grep -c 'secrets.AGENT_SIGNING_KEY')" = 1 ] || fail "the signing key reaches more than one step"
echo "PASS DEL-11 the agent release signs the agent files"

# DEL-13: every agent file has the agent's own version (DEL-16).
grep -qF 'version=$(bash deploy/version.sh . HEAD agent)' "$release" || fail "agent-release does not compute the agent's version"
grep -qF 'DALAN_AGENT_VERSION: ${{ needs.plan.outputs.version }}' "$release" || fail "agent-release does not give the agent its version"
grep -qF 'DALAN_AGENT_VERSION' "$root/tests/delivery/agent_smoke_test.sh" || fail "the agent smoke test does not take DALAN_AGENT_VERSION"
grep -q 'DALAN_AGENT_VERSION' "$ci" && fail "pr-checks gives the agent a release version"
echo "PASS DEL-13 the agent release builds the agent with its version"

# DEL-18: a system with no file is built once more on its fallback image; the files go out only when all are there.
for job in missing retry; do grep -qE "^  $job:" "$release" || fail "agent-release has no $job job"; done
grep -qF 'runs-on: ${{ matrix.fallback }}' "$release" || fail "the second try does not use the fallback image"
grep -qF 'include: ${{ fromJSON(needs.missing.outputs.systems) }}' "$release" || fail "the second try does not build only the missing systems"
jq -e 'all(.[]; .fallback != null)' "$systems" > /dev/null || fail "a system has no fallback image"
# DEL-21: no system waits for an arm64 Mac; macOS arm64 is built on an Intel Mac, which checks its CPU but cannot run it.
[ "$(jq -r '.[] | select(.rid == "osx-arm64") | .os + " " + .fallback + " " + (.cross | tostring)' "$systems")" = "macos-26-intel macos-15-intel true" ] \
  || fail "macOS arm64 is not built on an Intel Mac (arm64 Macs often give no machine)"
jq -e 'all(.[]; (.os + .fallback) | test("^macos-[0-9]+(macos-[0-9]+)?$") | not)' "$systems" > /dev/null || fail "a system waits for an arm64 Mac"
grep -qF "\${{ matrix.cross && '--no-run' || '' }}" "$release" || fail "a cross-built system is run on a CPU it is not for"
grep -qF 'Every system is there' "$release" || fail "the release does not check that every file is there"
# The publish job waits for the server's build (LOCK_WAIT of deploy/agent-deploy.sh) longer than its own timeout never.
lock_wait=$(sed -nE 's/.*LOCK_WAIT:-([0-9]+).*/\1/p' "$root/deploy/agent-deploy.sh" | head -n 1)
publish_timeout=$(awk '/^  publish:/ { on = 1 } on && /timeout-minutes:/ { print $2; exit }' "$release")
[ -n "$lock_wait" ] && [ $((publish_timeout * 60)) -gt "$lock_wait" ] || fail "the publish job times out ($publish_timeout min) before the server lock wait ($lock_wait s)"
echo "PASS DEL-18 a failed system is built again"
echo "PASS DEL-21 macOS arm64 is built on an Intel Mac"

# DEL-10: pr-checks uses Linux machines only; the tests file is deleted after the tests.
job() { awk -v name="  $1:" '$0 == name { on = 1; print; next } on && /^  [a-z]/ { exit } on' "$ci"; }
grep -qE 'macos|windows|-arm' "$ci" && fail "pr-checks starts a Mac, Windows or ARM machine"
job cleanup | grep -qF 'select(.name == "tests")' || fail "the tests file is not deleted after the tests"
job cleanup | grep -qF 'gh api -X DELETE' || fail "the tests file is not deleted after the tests"
echo "PASS DEL-10 pr-checks uses Linux only"

# DEL-14: each job runs for its parts only.
job build | grep -qxF "    if: needs.scope.outputs.build == 'true'" || fail "the build does not follow the parts"
job agent | grep -qxF "    if: needs.scope.outputs.agent == 'true'" || fail "the agent is built when the agent did not change"
job build | grep -qF 'TESTS: ${{ needs.scope.outputs.tests }}' && job build | grep -qF 'dotnet build "tests/$project" -c Release' ||
  fail "the build does not compile only the test projects that run"
job build | grep -qF 'Dalan.slnx' && fail "the build compiles the whole solution"
job build | grep -qF "if: needs.scope.outputs.server == 'true'" || fail "the release smoke test runs when the server did not change"
job test | grep -qF 'projects: ${{ fromJSON(needs.scope.outputs.tests) }}' || fail "the tests do not follow the parts"
job e2e | grep -qxF "    if: needs.scope.outputs.browser == 'true'" || fail "the browser tests do not follow the parts"
job docker | grep -qxF "    if: needs.scope.outputs.server == 'true'" || fail "the Docker image does not follow the server"
job checks | grep -qxF '    needs: scope' || fail "the checks do not run always"
job checks | grep -qF "if: needs.scope.outputs.build != 'true'" || fail "a run with no other part does not run the client tests"
job scope | grep -qF 'bash scripts/ci-scope.sh' || fail "the scope job does not use scripts/ci-scope.sh"
parts() { printf '%s\n' "$@" | bash "$scope" | grep -vE '^(tests|build|browser)=' | tr '\n' ' '; }
built() { printf '%s\n' "$@" | bash "$scope" | sed -n 's/^build=//p'; }
browser() { printf '%s\n' "$@" | bash "$scope" | sed -n 's/^browser=//p'; }
tests() { printf '%s\n' "$@" | bash "$scope" | sed -n 's/^tests=//p'; }
[ "$(parts client/src/pages/not-found.ts)" = "web=true server=false agent=false " ] || fail "client only: $(parts client/src/pages/not-found.ts)"
[ "$(tests client/src/pages/not-found.ts)" = '["Dalan.Host.Tests"]' ] || fail "client only tests: $(tests client/src/pages/not-found.ts)"
[ "$(tests client/examples/sign-in-with-dalan/node/server.ts)" = '["Dalan.Host.Tests","Dalan.Identity.Tests"]' ] ||
  fail "a docs example does not run its tests: $(tests client/examples/sign-in-with-dalan/node/server.ts)"
[ "$(parts agent/Dalan.Agent/Updater.cs)" = "web=false server=false agent=true " ] || fail "agent only: $(parts agent/Dalan.Agent/Updater.cs)"
[ "$(tests agent/Dalan.Agent/Updater.cs)" = '["Dalan.Sites.Tests Dalan.Console.Tests Dalan.Architecture.Tests"]' ] || fail "agent only tests: $(tests agent/Dalan.Agent/Updater.cs)"
[ "$(parts src/Relay/Dalan.Relay/Bots/BotEndpoints.cs)" = "web=false server=true agent=false " ] || fail "server: $(parts src/Relay/Dalan.Relay/Bots/BotEndpoints.cs)"
server_tests='["Dalan.Identity.Tests","Dalan.Relay.Tests","Dalan.Admin.Tests Dalan.Telegram.Tests","Dalan.Host.Tests","Dalan.Sites.Tests Dalan.Architecture.Tests"]'
all_tests="${server_tests/Dalan.Sites.Tests /Dalan.Sites.Tests Dalan.Console.Tests }"
[ "$(tests src/Relay/Dalan.Relay/Bots/BotEndpoints.cs)" = "$server_tests" ] || fail "server tests: $(tests src/Relay/Dalan.Relay/Bots/BotEndpoints.cs)"
[ "$(parts docs/UI.md openspec/specs/client/spec.md README.md)" = "web=false server=false agent=false " ] || fail "docs only runs a part"
[ "$(tests docs/UI.md)" = '[]' ] || fail "docs only runs .NET tests"
[ "$(built docs/UI.md)" = false ] || fail "docs only builds"
# CLI-37: an archive pull request (only openspec/) builds nothing, so the checks job runs the client tests, which read openspec/changes.
[ "$(built openspec/changes/archive/2026-12-22-m1-x/proposal.md openspec/changes/m1-x/proposal.md openspec/specs/sites/spec.md)" = false ] || fail "an archived change builds"
job checks | grep -A3 -F "if: needs.scope.outputs.build != 'true'" | grep -qF 'npm test' || fail "a pull request of only openspec/ does not run the client tests"
job build | grep -qF 'npm test' || fail "a pull request with code does not run the client tests"
# A change of only a test project runs only that project's group (Relay's test app is also in the Telegram tests).
[ "$(parts tests/Dalan.Identity.Tests/SessionTests.cs)" = "web=false server=false agent=false " ] || fail "a test only change is a part"
[ "$(tests tests/Dalan.Identity.Tests/SessionTests.cs)" = '["Dalan.Identity.Tests"]' ] || fail "test only: $(tests tests/Dalan.Identity.Tests/SessionTests.cs)"
[ "$(built tests/Dalan.Identity.Tests/SessionTests.cs)" = true ] || fail "a test only change is not built"
[ "$(tests tests/Dalan.Relay.Tests/RelayApp.cs)" = '["Dalan.Relay.Tests","Dalan.Admin.Tests Dalan.Telegram.Tests"]' ] ||
  fail "a Relay test change does not run the Telegram tests: $(tests tests/Dalan.Relay.Tests/RelayApp.cs)"
[ "$(tests client/src/a.ts tests/Dalan.Host.Tests/a.cs)" = '["Dalan.Host.Tests"]' ] || fail "a test group runs twice"
for file in tests/Shared/DalanApp.cs tests/Directory.Build.props tests/.editorconfig; do
  [ "$(parts "$file")$(tests "$file")" = "web=false server=false agent=false $all_tests" ] || fail "$file: $(parts "$file")$(tests "$file")"
done
[ "$(parts deploy/deploy.sh tests/deploy/deploy_test.sh .github/workflows/ui-test.yml)" = "web=false server=false agent=false " ] || fail "scripts only runs a part"
[ "$(parts nuget.config)" = "web=true server=true agent=true " ] || fail "an unknown file does not run every part"
[ "$(parts)" = "web=true server=true agent=true " ] || fail "a run on main itself does not run every part"
[ "$(parts .github/workflows/pr-checks.yml)" = "web=true server=true agent=true " ] || fail "a change of pr-checks does not run every part"
[ "$(parts scripts/publish.sh)" = "web=false server=true agent=false " ] || fail "a change of the release build is not Server"
[ "$(parts tests/console/test_dalan_console.py)" = "web=false server=false agent=true " ] || fail "the console tests are not Agent"
[ "$(parts tests/contract/console_contract.py)" = "web=false server=false agent=true " ] || fail "the contract test is not Agent"
# The site and the SDK (the agent) do not start each other's jobs.
for file in src/Sites/Dalan.Sites/Proxy/SiteProxy.cs src/Sites/Dalan.Sites/Downloads/AgentDownloads.cs src/Sites/Dalan.Sites.Contracts/ISiteDirectory.cs; do
  [ "$(parts "$file")" = "web=false server=true agent=false " ] || fail "a change of the sites service builds the agent: $(parts "$file")"
  [ "$(tests "$file")" = "$server_tests" ] || fail "sites service tests: $(tests "$file")"
done
for file in agent/Dalan.Agent/Updater.cs agent/Dalan.Console/Launcher.cs agent/VERSION; do
  [ "$(browser "$file")" = false ] || fail "$file runs the browser tests"
done
[ "$(parts client/src/a.ts agent/Dalan.Agent/Updater.cs)" = "web=true server=false agent=true " ] || fail "a change of both does not run both"
[ "$(tests client/src/a.ts agent/Dalan.Agent/Updater.cs)" = '["Dalan.Host.Tests","Dalan.Sites.Tests Dalan.Console.Tests Dalan.Architecture.Tests"]' ] || fail "both: $(tests client/src/a.ts agent/Dalan.Agent/Updater.cs)"
[ "$(parts src/Relay/a.cs agent/Dalan.Agent/Updater.cs)$(tests src/Relay/a.cs agent/Dalan.Agent/Updater.cs)" = "web=false server=true agent=true $all_tests" ] || fail "server and agent do not run every .NET test"
# What only the agent's jobs run compiles nothing of the site.
for file in tests/console/test_dalan_console.py tests/contract/console_contract.py tests/delivery/agent_smoke_test.sh tests/delivery/console_smoke_test.sh; do
  [ "$(parts "$file")$(tests "$file")$(built "$file")" = "web=false server=false agent=true []false" ] || fail "$file: $(parts "$file")$(tests "$file")$(built "$file")"
done
[ "$(parts tests/contract/bridge.py)$(built tests/contract/bridge.py)" = "web=false server=false agent=false false" ] || fail "the bridge test, which bridge-test runs, starts a part"
# Shared files run every part that uses them.
for file in global.json Directory.Build.props Directory.Packages.props; do
  [ "$(parts "$file")$(tests "$file")" = "web=false server=true agent=true $all_tests" ] || fail "$file: $(parts "$file")$(tests "$file")"
done
[ "$(parts ui/tokens.css)$(tests ui/tokens.css)" = 'web=true server=false agent=false ["Dalan.Host.Tests","Dalan.Sites.Tests"]' ] || fail "ui: $(parts ui/tokens.css)$(tests ui/tokens.css)"
[ "$(parts scripts/ci-scope.sh)$(tests scripts/ci-scope.sh)" = "web=true server=true agent=true $all_tests" ] || fail "a change of the parts themselves does not run every part"
[ "$(tests nuget.config)" = "$all_tests" ] || fail "an unknown file does not run every .NET test"
[ "$(parts tests/delivery/release_smoke_test.sh)" = "web=false server=true agent=false " ] || fail "the release smoke test is not Server"
[ "$(tests scripts/sign-agent.sh)" = '["Dalan.Sites.Tests"]' ] || fail "a change of the signing script does not run its .NET test"
# The browser tests: the client, the server, their own files and the console's page.
for file in client/src/a.ts ui/tokens.css src/Relay/a.cs nuget.config tests/client-e2e/console.spec.ts agent/Dalan.Agent/Console/web/app.css agent/Dalan.Agent/Console/ui/tokens.css; do
  [ "$(browser "$file")" = true ] || fail "$file does not run the browser tests"
done
[ "$(parts tests/client-e2e/console.spec.ts)$(built tests/client-e2e/console.spec.ts)" = "web=false server=false agent=false false" ] || fail "a browser test builds the server"
[ "$(browser docs/UI.md)" = false ] || fail "docs only runs the browser tests"
echo "PASS DEL-14 pr-checks runs only the changed parts"

# DEL-22: the contract test runs by itself: for each pull request with an agent, and on every system of the release that runs its file.
job agent | grep -qF 'bash tests/contract/console_contract.sh agent-out/dalan "agent-out/dalan console"' || fail "pr-checks does not run the contract test"
awk '/^    steps: &build/ { on = 1 } on && /upload-artifact/ { exit } on' "$release" | grep -qF 'bash tests/contract/console_contract.sh' ||
  fail "agent-release does not run the contract test before it keeps the file"
# Check 5 of the contract test reads the site's guide: a client change that rewords a quoted message fails here, with no agent built.
while IFS= read -r quote; do
  grep -qF "quote: \"$quote\"" "$root/client/src/consoleGuideText.ts" || fail "the site's guide does not quote the contract test's message: $quote"
done < <(sed -n 's/^QUOTES = //p' "$root/tests/contract/console_contract.py" | jq -re '.[]' || echo "no QUOTES in console_contract.py")
echo "PASS DEL-22 the contract test runs in pr-checks and in the agent release"

# DEL-23: the separate console: all its tests on Linux x64 in pr-checks, its file and the contract on the other systems.
separate="$root/.github/workflows/console-build.yml"
job console | grep -qxF "    if: needs.scope.outputs.agent == 'true'" || fail "the separate console does not follow the agent"
job console | grep -qF 'bash tests/contract/console_contract.sh agent-out/dalan console-out/console' || fail "pr-checks does not run the contract test with the separate console"
job console | grep -qF 'CONSOLE_BIN="$PWD/console-out/console" tests/console/run' || fail "pr-checks does not run the console tests with the separate console"
on_block "$separate" | grep -qxF '  pull_request:' || fail "console-build does not start by itself"
for path in 'agent/Dalan.Console/**' 'agent/Dalan.Agent/Console/**' 'tests/contract/**'; do
  on_block "$separate" | grep -qF "'$path'" || fail "console-build does not start for $path"
done
on_block "$separate" | grep -qF "'!tests/contract/bridge.*'" || fail "console-build starts for the bridge test, which it does not run"
grep -qF 'include: ${{ fromJSON(needs.plan.outputs.systems) }}' "$separate" || fail "console-build does not build the systems of agent-systems.json"
grep -qF 'bash tests/contract/console_contract.sh agent-out/dalan console-out/console' "$separate" || fail "console-build does not run the contract test"
grep -qE 'secrets\.|upload-artifact' "$separate" && fail "console-build reads a secret or keeps a file"
[ "$(parts agent/Dalan.Console/Launcher.cs)" = "web=false server=false agent=true " ] || fail "the separate console is not Agent"
echo "PASS DEL-23 the separate console is built and tested by itself"

# DEL-27: the bridge from 2.217.0 to the released console is tested by itself, on every system whose file runs there.
bridge="$root/.github/workflows/bridge-test.yml"
on_block "$bridge" | grep -qxF '  pull_request:' || fail "bridge-test does not start by itself"
for path in 'agent/Dalan.Agent/*.cs' 'tests/contract/**'; do
  on_block "$bridge" | grep -qF "'$path'" || fail "bridge-test does not start for $path"
done
grep -qF "map(select(.cross != true))" "$bridge" || fail "bridge-test does not take the systems of agent-systems.json that run their file"
grep -qF 'bash tests/contract/bridge.sh old-out/dalan agent-out/dalan release' "$bridge" || fail "bridge-test does not run the bridge test"
grep -qE 'secrets\.|upload-artifact' "$bridge" && fail "bridge-test reads a secret or keeps a file"
echo "PASS DEL-27 the bridge test runs by itself on every system"

# DEL-20: the agent is built on its own machine next to the build; packages and the browser come from a cache.
job build | grep -qF 'agent_smoke_test.sh' && fail "the build waits for the agent"
job agent | grep -qxF '    needs: scope' || fail "the agent job waits for another job"
for name in build agent console; do
  job "$name" | grep -qF 'path: ~/.nuget/packages' || fail "the $name job has no NuGet cache"
done
job e2e | grep -qF 'path: ~/.cache/ms-playwright' || fail "the browser tests have no browser cache"
job e2e | grep -qF 'cache: npm' || fail "the browser tests have no npm cache"
echo "PASS DEL-20 the agent builds in parallel and the jobs use caches"

# DEL-17: one result job reads every part.
job result | grep -qxF '    needs: [scope, build, agent, console, test, checks, e2e, docker]' || fail "the result does not read every part"
job result | grep -qxF '    if: always()' || fail "the result does not always run"
result=$(job result | sed -n '/^        run: |/,$p' | sed '1d; s/^          //')
check() { NEEDS="$1" bash -euo pipefail -c "$result" > /dev/null 2>&1; }
check '{"scope":{"result":"success"},"build":{"result":"skipped"},"checks":{"result":"success"}}' || fail "skipped parts fail the result"
check '{"scope":{"result":"success"},"e2e":{"result":"failure"},"checks":{"result":"success"}}' && fail "a failed part passes the result"
check '{"scope":{"result":"success"},"test":{"result":"cancelled"}}' && fail "a cancelled part passes the result"
check '{"scope":{"result":"failure"},"checks":{"result":"success"}}' && fail "a failed scope passes the result"
echo "PASS DEL-17 the result fails only when a part that ran failed"
