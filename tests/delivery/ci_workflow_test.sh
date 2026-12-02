#!/usr/bin/env bash
# Rule: DEL-01
# Rule: DEL-06
# Rule: DEL-08
# Rule: DEL-10
# The gate is scripts/ci.sh on the owner's computer; the GitHub workflow runs the same steps, only by hand.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
ci="$root/.github/workflows/ci.yml"
local_ci="$root/scripts/ci.sh"
fail() { echo "FAIL: $*"; exit 1; }

[ -f "$local_ci" ] || fail "scripts/ci.sh is missing"
# The steps both must run, word for word.
for gate in 'npm ci' 'npm run check' 'npm run build' 'npm test' 'dotnet build Dalan.slnx -c Release' \
            'openspec@2.1.0 validate --all --strict' 'docker build'; do
  grep -qF "$gate" "$ci" || fail "the workflow does not run: $gate"
  grep -qF "$gate" "$local_ci" || fail "scripts/ci.sh does not run: $gate"
done
# Every script either one runs, the other runs too; every test script in tests/ is in both.
scripts() { grep -oE '(tests|scripts)/[A-Za-z0-9_./-]+\.sh' "$1" | sort -u; }
[ "$(scripts "$ci")" = "$(scripts "$local_ci")" ] ||
  fail "the workflow and scripts/ci.sh run different scripts: $(diff <(scripts "$ci") <(scripts "$local_ci") | grep '^[<>]' | tr '\n' ' ')"
for test in "$root"/tests/*/*_test.sh; do
  file="${test#"$root/"}"
  scripts "$local_ci" | grep -qx "$file" || fail "scripts/ci.sh does not run $file"
done
# The test jobs run the projects in their lists, ci.sh runs the solution: a new test project must be in both.
for project in "$root"/tests/Dalan.*.Tests; do
  name=$(basename "$project")
  grep -qE "^          - (.* )?$name( .*)?\$" "$ci" || fail "the workflow does not test $name"
  grep -qF "tests/$name/$name.csproj" "$root/Dalan.slnx" || fail "Dalan.slnx (scripts/ci.sh) does not test $name"
done
grep -qF 'dotnet test' "$local_ci" || fail "scripts/ci.sh does not run the .NET tests"
grep -q 'continue-on-error' "$ci" && fail "a CI step may not ignore its failure"
grep -qx 'set -euo pipefail' "$local_ci" || fail "scripts/ci.sh does not stop on errors"
echo "PASS DEL-01 the workflow and scripts/ci.sh run the same gates"

# ci.sh with fake tools: a missing tool fails at once by name; a failing step prints FAIL and stops the run.
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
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

# No push, pull request or merge starts GitHub CI or a deploy; a run by hand deploys only with deploy on.
grep -qE '^  (push|pull_request|pull_request_target|schedule):' "$ci" && fail "the workflow starts by itself"
grep -qE '^  workflow_dispatch:' "$ci" || fail "the workflow cannot run by hand"
grep -qxF '    if: inputs.deploy' "$ci" || fail "the deploy does not wait for deploy to be ticked"
echo "PASS DEL-06 the server builds main; GitHub deploys only when run by hand"

# DEL-08: every agent file the server offers (AGT-10) is built by a run by hand, and the deploy puts them in the release's agent folder.
for file in dalan-linux-x64 dalan-linux-arm64 dalan-windows-x64.exe dalan-macos-arm64 dalan-macos-x64; do
  grep -qF "$file" "$ci" || fail "CI does not build $file"
  grep -qF "\"$file\"" "$root/src/Sites/Dalan.Sites/Downloads/AgentDownloads.cs" || fail "the server does not offer $file"
done
grep -qE '^    needs: \[.*agent.*\]' "$ci" || fail "the deploy does not wait for the agent files"
grep -qF 'mv agent-files/* out/agent/' "$ci" || fail "the deploy does not put the agent files in the release"
grep -qF '"AgentFolder": "agent"' "$root/src/Dalan.Host/appsettings.json" || fail "Sites:AgentFolder is not the release's agent folder"
echo "PASS DEL-08 the agent for every system is built and deployed"

# DEL-12: Windows on ARM, built and run on GitHub's ARM64 Windows machine, offered by the server.
grep -qF '{ os: windows-11-arm, rid: win-arm64, from: dalan.exe, file: dalan-windows-arm64.exe }' "$ci" || fail "CI does not build dalan-windows-arm64.exe on ARM64 Windows"
grep -qF '"dalan-windows-arm64.exe"' "$root/src/Sites/Dalan.Sites/Downloads/AgentDownloads.cs" || fail "the server does not offer dalan-windows-arm64.exe"
echo "PASS DEL-12 the agent for Windows on ARM is built and offered"

# DEL-11: the release signs the agent files with the repository secret, in a step of its own, before the deploy.
grep -qF 'AGENT_SIGNING_KEY: ${{ secrets.AGENT_SIGNING_KEY }}' "$ci" || fail "the release does not get the signing key"
grep -qF 'bash scripts/sign-agent.sh out/agent' "$ci" || fail "the release does not sign the agent files"
[ "$(grep -c 'secrets.AGENT_SIGNING_KEY' "$ci")" = 1 ] || fail "the signing key reaches more than one step"
echo "PASS DEL-11 the release signs the agent files"

# DEL-13: in a release every agent file has the release commit's version (deploy/version.sh, OPS-17).
[ "$(grep -c 'DALAN_AGENT_VERSION: ${{ inputs.deploy && steps.version.outputs.version || '"''"' }}' "$ci")" = 2 ] \
  || fail "the release does not give both agent builds its version"
[ "$(grep -c 'run: version=$(bash deploy/version.sh . HEAD) \&\& echo "version=${version#v}" >> "$GITHUB_OUTPUT"' "$ci")" = 2 ] \
  || fail "the agent builds do not compute the release version"
grep -qF 'DALAN_AGENT_VERSION' "$root/tests/delivery/agent_smoke_test.sh" || fail "the agent smoke test does not take DALAN_AGENT_VERSION"
echo "PASS DEL-13 a release builds the agent with its version"

# DEL-10: a private repository pays for minutes. Mac, Windows and ARM machines, the Docker image and the release files
# only in a release (deploy on); a normal run is Linux only.
job() { awk -v name="  $1:" '$0 == name { on = 1; print; next } on && /^  [a-z]/ { exit } on' "$ci"; }
for name in agent docker; do
  job "$name" | grep -qxF '    if: inputs.deploy' || fail "job $name runs without a release"
done
other_jobs=$(awk '/^  agent:/ { skip = 1; next } /^  [a-z]/ { skip = 0 } !skip' "$ci")
grep -qE 'macos|windows|-arm' <<< "$other_jobs" && fail "a job outside the release builds on Mac, Windows or ARM"
[ "$(job build | grep -c -- '- if: inputs.deploy')" = 2 ] || fail "the build keeps the release files without a release"
for name in build e2e; do
  job "$name" | grep -qxF "    if: needs.scope.outputs.code == 'true'" || fail "job $name runs for a change of only docs"
done
job checks | grep -qxF '    needs: scope' || fail "the checks do not know the scope"
job checks | grep -qF "if: needs.scope.outputs.code != 'true'" || fail "a change of only docs does not run the client tests"
job checks | grep -qF 'run: npm ci && npm run build && npm test' || fail "the client tests of a docs-only run have no built client"
job cleanup | grep -qF 'select(.name == "tests")' || fail "the tests file is not deleted after the tests"
job cleanup | grep -qF 'gh api -X DELETE' || fail "the tests file is not deleted after the tests"

# The scope step itself, on a small repository: docs only, code, a release and main itself.
scope=$(job scope | sed -n '/code=true/,/>> "$GITHUB_OUTPUT"/p' | sed 's/^          //')
[ -n "$scope" ] || fail "the scope job has no scope step"
repo="$tmp/repo"; git init -q -b main "$repo"
(cd "$repo" && git -c user.email=t@t -c user.name=t commit -q --allow-empty -m start && git update-ref refs/remotes/origin/main HEAD)
run_scope() { (cd "$repo" && GITHUB_OUTPUT="$tmp/out" RELEASE="$1" bash -euo pipefail -c "$scope" > /dev/null && cat "$tmp/out"); }
change() { (cd "$repo" && git checkout -q -B "b$RANDOM" origin/main && for f in "$@"; do mkdir -p "$(dirname "$f")"; echo x > "$f"; done &&
  git add -A && git -c user.email=t@t -c user.name=t commit -q -m change); }
rm -f "$tmp/out"; [ "$(run_scope false)" = code=true ] || fail "a run on main is not a full run"
change docs/UI.md docs/images/a.png openspec/specs/a/spec.md README.md
rm -f "$tmp/out"; [ "$(run_scope false)" = code=false ] || fail "a change of only docs is a full run"
rm -f "$tmp/out"; [ "$(run_scope true)" = code=true ] || fail "a release of a docs change is not a full run"
change docs/UI.md client/src/app.ts
rm -f "$tmp/out"; [ "$(run_scope false)" = code=true ] || fail "a code change is not a full run"
echo "PASS DEL-10 Mac, Windows and ARM only in a release; a change of only docs runs only the checks"
