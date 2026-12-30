#!/usr/bin/env bash
# Rules: OPS-16, OPS-17
# Rule: DEL-08
# Rule: DEL-11
# Rule: DEL-25
# Rule: DEL-06
# Rule: OPS-23
# Rule: OPS-27
# Rule: OPS-29
# deploy/pull-deploy.sh against a local git repository whose build and deploy scripts are fakes.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
script="$root/deploy/pull-deploy.sh"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
export RETRY_WAITS="0 0 0" DEPLOY_DIR="$tmp/dalan" DALAN_REPO="$tmp/origin.git"
mkdir -p "$DEPLOY_DIR/releases/old/agent"
echo windows > "$DEPLOY_DIR/releases/old/agent/dalan-windows-x64.exe"
echo mac > "$DEPLOY_DIR/releases/old/agent/dalan-macos-arm64"
# A folder left in the running agent folder (a wrong upload) is not an agent file: it must not stop the build.
mkdir -p "$DEPLOY_DIR/releases/old/agent/Dalan.Agent" && echo code > "$DEPLOY_DIR/releases/old/agent/Dalan.Agent/Program.cs"
ln -s "$DEPLOY_DIR/releases/old" "$DEPLOY_DIR/current"

# Every git call is written down, then the real git runs.
mkdir "$tmp/bin"
printf '#!/bin/bash\necho "git $*" >> "%s/git.log"\nexec %s "$@"\n' "$tmp" "$(command -v git)" > "$tmp/bin/git"
chmod +x "$tmp/bin/git"
export PATH="$tmp/bin:$PATH"

# The repository: a build that makes the Linux agent (or fails when FAIL is in the file),
# and a deploy that records its call (and fails, as after a rollback, when NOTREADY is in the file).
work="$tmp/work"; git init -q -b main "$work"
mkdir -p "$work/scripts" "$work/deploy"
cp "$root/deploy/version.sh" "$work/deploy/version.sh"
cat > "$work/scripts/build-release.sh" <<'SH'
#!/bin/bash
grep -qx FAIL "$(dirname "$0")/../state" && exit 1
env | grep -E '^(MSBUILDDISABLENODEREUSE|DOTNET_CLI_USE_MSBUILD_SERVER|UseSharedCompilation)=' | sort > "$DEPLOY_DIR/build.env"
mkdir -p "$1/agent" && echo linux > "$1/agent/dalan-linux-x64"
SH
cat > "$work/deploy/deploy.sh" <<'SH'
#!/bin/bash
[ "$DEPLOY_HOST" = local ] || exit 9
echo "deploy $2" >> "$DEPLOY_DIR/deploys.log"; echo "$3" >> "$DEPLOY_DIR/versions.log"
if grep -qx NOTREADY "$(dirname "$0")/../state"; then echo "Release $2 is not ready after 30s" >&2; exit 1; fi
cp -r "$1" "$DEPLOY_DIR/releases/$2"
SH
commit() { echo "$1" > "$work/state"; git -C "$work" add -A; git -C "$work" -c user.name=t -c user.email=t@t commit -qm "$1"; }
deploys() { wc -l < "$DEPLOY_DIR/deploys.log"; }
echo socket > "$work/deploy/dalan-icon.socket"
commit ok
git clone -q --bare "$work" "$DALAN_REPO"
version=$(git -C "$work" rev-parse HEAD | cut -c1-12)

bash "$script" > /dev/null || fail "first run failed"
[ "$(cat "$DEPLOY_DIR/deploys.log")" = "deploy $version" ] || fail "main not deployed: $(cat "$DEPLOY_DIR/deploys.log")"
[ -f "$DEPLOY_DIR/releases/$version/agent/dalan-windows-x64.exe" ] || fail "the Windows agent of the running release was lost"
[ -f "$DEPLOY_DIR/releases/$version/agent/dalan-macos-arm64" ] || fail "the macOS agent of the running release was lost"
[ -f "$DEPLOY_DIR/releases/$version/agent/dalan-linux-x64" ] || fail "the new Linux agent is not in the release"
[ ! -e "$DEPLOY_DIR/releases/$version/agent/Dalan.Agent" ] || fail "a folder of the running agent folder was copied"
: > "$tmp/git.log"
bash "$script" > /dev/null || fail "second run failed"
[ "$(deploys)" = 1 ] || fail "the same commit was deployed twice"
echo "PASS OPS-16 DEL-08 the server builds and deploys a new main once, with the running Windows and macOS agents"

# Rule: OPS-27 a deploy stages its units and tools for dalan-units.path
[ "$(cat "$DEPLOY_DIR/staged/stamp")" = "$version" ] || fail "no stamp of $version in staged/"
cmp -s "$work/deploy/deploy.sh" "$DEPLOY_DIR/staged/deploy.sh" || fail "the commit's deploy/ scripts are not staged"
cmp -s "$work/deploy/dalan-icon.socket" "$DEPLOY_DIR/staged/dalan-icon.socket" || fail "icon socket not staged"
echo "PASS OPS-27 a deploy stages the commit's units and tools, then writes the stamp"

# Rule: OPS-23 the build starts no build server that stays in memory
[ "$(cat "$DEPLOY_DIR/build.env")" = "$(printf 'DOTNET_CLI_USE_MSBUILD_SERVER=0\nMSBUILDDISABLENODEREUSE=1\nUseSharedCompilation=false')" ] \
  || fail "the build does not get the no-build-server settings: $(cat "$DEPLOY_DIR/build.env")"
echo "PASS OPS-23 the build runs with no MSBuild node reuse, no MSBuild server and no shared compiler"

grep -qx "git ls-remote --exit-code $DALAN_REPO refs/heads/main" "$tmp/git.log" || fail "not asked for refs/heads/main only: $(cat "$tmp/git.log")"
[ "$(wc -l < "$tmp/git.log")" = 1 ] || fail "a run with nothing new did more than ask: $(cat "$tmp/git.log")"
echo "PASS OPS-16 nothing new: only git ls-remote of refs/heads/main"

# Another branch is never built, even when DALAN_BRANCH names it, and never fetched.
git -C "$work" checkout -q -b feature; commit feature; git -C "$work" push -q "$DALAN_REPO" feature
: > "$tmp/git.log"
DALAN_BRANCH=feature bash "$script" > /dev/null || fail "run with a new branch failed"
[ "$(deploys)" = 1 ] || fail "another branch was deployed"
grep -q feature "$tmp/git.log" && fail "another branch was asked for or fetched: $(cat "$tmp/git.log")"
git -C "$DEPLOY_DIR/src" rev-parse -q --verify refs/remotes/origin/feature >/dev/null && fail "another branch is in the server's copy"
git -C "$work" checkout -q main
echo "PASS OPS-16 another branch is never built"

commit FAIL; git -C "$work" push -q "$DALAN_REPO" main
bash "$script" > /dev/null 2>&1 && fail "a failed build must fail the run"
bash "$script" > /dev/null 2>&1 || fail "a failed commit must not be built again"
[ "$(deploys)" = 1 ] || fail "a failed build was deployed"
echo "PASS OPS-16 a failed build keeps the running release and is not tried again"

commit NOTREADY; git -C "$work" push -q "$DALAN_REPO" main
bash "$script" > /dev/null 2> "$tmp/err" && fail "a failed deploy must fail the run"
grep -q 'not ready' "$tmp/err" || fail "the reason is not in the journal: $(cat "$tmp/err")"
grep -q 'not tried again' "$tmp/err" || fail "the run does not say it gives up the commit: $(cat "$tmp/err")"
bash "$script" > /dev/null 2>&1 || fail "a failed deploy must not be deployed again"
[ "$(deploys)" = 2 ] || fail "a failed deploy was tried again: $(cat "$DEPLOY_DIR/deploys.log")"
echo "PASS OPS-16 a deploy that rolls back is in the journal and not tried again"

commit ok2; git -C "$work" push -q "$DALAN_REPO" main
: > "$tmp/git.log"
(flock 9; bash "$script" > /dev/null) 9> "$DEPLOY_DIR/pull.lock" || fail "a run that finds another one must stop quietly"
[ ! -s "$tmp/git.log" ] || fail "a second run at once did work: $(cat "$tmp/git.log")"
[ "$(deploys)" = 2 ] || fail "a second run at once deployed"
echo "PASS OPS-16 two runs never overlap"

DALAN_REPO="$tmp/nowhere.git" bash "$script" > /dev/null 2>&1 && fail "a failed fetch must fail the run"
bash "$script" > /dev/null || fail "the next run after a failed fetch failed"
[ "$(deploys)" = 3 ] || fail "the next run after a failed fetch did not deploy"
echo "PASS OPS-16 a failed fetch fails the run, the next run tries again"

# Rule: OPS-17 the version is v<main>.<major>.<revision>: a new main in VERSION starts at .0.0, a code commit raises major; the release folder keeps the sha name
echo 1.1 > "$work/VERSION"
commit "version 1.1"
git -C "$work" push -q "$DALAN_REPO" main
sha=$(git -C "$work" rev-parse HEAD | cut -c1-12)
bash "$script" > /dev/null || fail "the run after VERSION changed failed"
[ "$(tail -1 "$DEPLOY_DIR/deploys.log")" = "deploy $sha" ] || fail "the release is not named by the sha: $(tail -1 "$DEPLOY_DIR/deploys.log")"
[ "$(tail -1 "$DEPLOY_DIR/versions.log")" = "v1.0.0" ] || fail "a new main does not start at .0.0: $(tail -1 "$DEPLOY_DIR/versions.log")"
[ -d "$DEPLOY_DIR/releases/$sha" ] || fail "no releases/$sha"
commit "next update"
git -C "$work" push -q "$DALAN_REPO" main
bash "$script" > /dev/null || fail "the next update failed"
[ "$(tail -1 "$DEPLOY_DIR/versions.log")" = "v1.1.0" ] || fail "a code update does not raise major: $(tail -1 "$DEPLOY_DIR/versions.log")"
echo "PASS OPS-17 the version is v<main>.<major>.<revision>; a new main starts at .0.0, a code update raises major; the folder keeps the sha"

# Rule: OPS-16 the copy setup installed only fetches; the steps come from the commit it builds, so a change to this
# script reaches the server with the next build (the installed copy made the old version text, and the footer showed none).
installed="$tmp/installed-pull-deploy.sh"
# An installed copy with older steps (it makes an old version text); deploy_test.sh covers a copy from before the handover.
sed 's/^shown=\$(bash .*version\.sh.*$/shown="old-text"/' "$script" > "$installed"
grep -q 'shown="old-text"' "$installed" || fail "the test could not make an old installed copy"
grep -q 'shown="old-text"' "$installed" || fail "the test could not make an old installed copy"
cp "$script" "$work/deploy/pull-deploy.sh"
commit "pull-deploy in the repository"
git -C "$work" push -q "$DALAN_REPO" main
before=$(deploys)
bash "$installed" > /dev/null || fail "the run of the installed copy failed"
[ "$(deploys)" = $((before + 1)) ] || fail "the commit was not deployed exactly once: $(( $(deploys) - before ))"
[ "$(tail -1 "$DEPLOY_DIR/versions.log")" = "v1.2.0" ] || fail "the old installed copy chose the version: $(tail -1 "$DEPLOY_DIR/versions.log")"
echo "PASS OPS-16 the installed copy hands over to the pull-deploy.sh of the commit it builds"

# Rule: OPS-17 a commit that changes only docs (openspec/, docs/, *.md) raises the revision; the next code commit raises
# major and sets the revision back to 0; VERSION with the same main ("1.1" to "1") starts nothing new.
shown() { bash "$root/deploy/version.sh" "$work" HEAD; }
docs_commit() { mkdir -p "$work/$(dirname "$1")"; echo "$2" > "$work/$1"; git -C "$work" add -A; git -C "$work" -c user.name=t -c user.email=t@t commit -qm "$2"; }
docs_commit openspec/changes/m1/tasks.md "archive m1"
[ "$(shown)" = "v1.2.1" ] || fail "an openspec-only commit does not raise the revision: $(shown)"
docs_commit README.md "readme"
docs_commit docs/SERVER.md "docs"
[ "$(shown)" = "v1.2.3" ] || fail "*.md and docs/ commits do not raise the revision: $(shown)"
commit "a fix"
[ "$(shown)" = "v1.3.0" ] || fail "a code commit after docs does not raise major: $(shown)"
echo 1 > "$work/VERSION"; git -C "$work" add -A; git -C "$work" -c user.name=t -c user.email=t@t commit -qm "same main"
[ "$(shown)" = "v1.4.0" ] || fail "VERSION with the same main started again: $(shown)"
echo 2 > "$work/VERSION"; commit "main 2"
[ "$(shown)" = "v2.0.0" ] || fail "a new main does not start at .0.0: $(shown)"
echo "PASS OPS-17 docs-only commits raise the revision, code commits raise major, a new main starts at .0.0"

# The units and the build: every minute; /health before the switch (build-release.sh), /ready after it (deploy.sh).
grep -qx 'OnUnitInactiveSec=1min' "$root/deploy/dalan-pull.timer" || fail "the timer does not run every minute"
grep -qF 'tests/delivery/release_smoke_test.sh' "$root/scripts/build-release.sh" || fail "no /health smoke test before the switch"
grep -qF '/ready' "$root/deploy/deploy.sh" || fail "no /ready check after the switch"
echo "PASS OPS-16 every minute; /health before the switch, /ready after it"

# Exercise the real build decision. Stand in for the expensive commands and record each call.
cp "$root/scripts/build-release.sh" "$work/scripts/"
mkdir -p "$work/agent" "$work/client" "$work/tests/delivery"
echo 2 > "$work/agent/VERSION"
echo 'mkdir -p "$1" && touch "$1/Dalan.Host"' > "$work/scripts/publish.sh"
printf '#!/bin/bash\necho "$*" >> "$DEPLOY_DIR/steps"\n' > "$tmp/bin/npm"
chmod +x "$tmp/bin/npm"
echo 'test -f "$1/Dalan.Host" && echo health >> "$DEPLOY_DIR/steps"' > "$work/tests/delivery/release_smoke_test.sh"
cat > "$work/tests/delivery/agent_smoke_test.sh" <<'SH'
echo agent >> "$DEPLOY_DIR/steps"
mkdir -p "$1" && echo linux > "$1/dalan"
SH
touch "$work/client/package.json"
site_steps=$(printf 'run check\ntest\nhealth')
failures=0
expect_steps() {
  actual=$(cat "$DEPLOY_DIR/steps")
  if [ "$actual" != "$2" ]; then
    echo "FAIL $1: expected [${2//$'\n'/,}], got [${actual//$'\n'/,}]"
    failures=$((failures + 1))
  fi
  : > "$DEPLOY_DIR/steps"
}

# Rule: DEL-11 a running release with a signed manifest keeps its signed agent files; the server's own Linux build never replaces them.
echo "signed linux" > "$DEPLOY_DIR/releases/old/agent/dalan-linux-x64"
echo '{"version":"1"}' > "$DEPLOY_DIR/releases/old/agent/manifest.json"
echo sig > "$DEPLOY_DIR/releases/old/agent/manifest.sig"
cp "$script" "$work/deploy/pull-deploy.sh"
commit "after a signed release"; git -C "$work" push -q "$DALAN_REPO" main
sha=$(git -C "$work" rev-parse HEAD | cut -c1-12)
bash "$script" > /dev/null || fail "the run after a signed release failed"
[ "$(cat "$DEPLOY_DIR/releases/$sha/agent/dalan-linux-x64")" = "signed linux" ] || fail "the server's build replaced the signed Linux agent"
cmp -s "$DEPLOY_DIR/releases/old/agent/manifest.sig" "$DEPLOY_DIR/releases/$sha/agent/manifest.sig" || fail "the signature was not kept"
expect_steps "DEL-25 signed agent" "$site_steps"
echo "PASS DEL-11 a server build keeps the signed agent files of the running release"

# Rule: DEL-25 a signed old door does not suppress the first Linux build for the new door.
echo 3 > "$work/agent/VERSION"
commit "first v3"; git -C "$work" push -q "$DALAN_REPO" main
sha=$(git -C "$work" rev-parse HEAD | cut -c1-12)
bash "$script" > /dev/null || fail "the first v3 build failed"
expect_steps "DEL-25 first v3" "$site_steps"$'\nagent'
grep -qx linux "$DEPLOY_DIR/releases/$sha/agent-v3/dalan-linux-x64" || fail "no Linux agent at the new door"
grep -qx 'signed linux' "$DEPLOY_DIR/releases/$sha/agent/dalan-linux-x64" || fail "lost the signed old door"

# Rule: DEL-25 a server build keeps both signed folders without building either agent.
mkdir -p "$DEPLOY_DIR/releases/old/agent-v3/left"
echo "signed slim" > "$DEPLOY_DIR/releases/old/agent-v3/dalan-linux-x64"
echo '{"version":"3.0.0"}' > "$DEPLOY_DIR/releases/old/agent-v3/manifest.json"
echo sig3 > "$DEPLOY_DIR/releases/old/agent-v3/manifest.sig"
commit "with a v3 door"; git -C "$work" push -q "$DALAN_REPO" main
sha=$(git -C "$work" rev-parse HEAD | cut -c1-12)
bash "$script" > /dev/null || fail "the run with a v3 door failed"
for file in dalan-linux-x64 manifest.json manifest.sig; do
  for folder in agent agent-v3; do
    cmp -s "$DEPLOY_DIR/releases/old/$folder/$file" "$DEPLOY_DIR/releases/$sha/$folder/$file" || fail "$folder/$file was not kept"
  done
done
[ ! -e "$DEPLOY_DIR/releases/$sha/agent-v3/left" ] || fail "a folder left in agent-v3 was copied"
expect_steps "DEL-25 signed v3" "$site_steps"
echo "PASS DEL-25 a server build keeps the signed files of both doors"

# Rule: DEL-06 a standalone build always includes Linux, even with DEPLOY_DIR set.
bash "$work/scripts/build-release.sh" "$tmp/manual" || fail "standalone build failed"
expect_steps "DEL-06 standalone" "$site_steps"$'\nagent'
grep -qx linux "$tmp/manual/agent-v3/dalan-linux-x64" || fail "no Linux agent in standalone build"

# Rule: OPS-29 a merge that changes only the agent, its console tests or the workflows is not built; the next site commit is.
cp "$script" "$work/deploy/pull-deploy.sh"
commit "site before agent"; git -C "$work" push -q "$DALAN_REPO" main
bash "$script" > /dev/null || fail "the site commit before the agent failed"
# The fake deploy.sh does not switch: point current at the new release, as the real one does.
ln -sfn "$DEPLOY_DIR/releases/$(git -C "$work" rev-parse HEAD | cut -c1-12)" "$DEPLOY_DIR/current"
before=$(deploys)
mkdir -p "$work/agent/Dalan.Agent" "$work/tests/console" "$work/.github/workflows"
echo a > "$work/agent/Dalan.Agent/Updater.cs"; echo b > "$work/tests/console/run"; echo c > "$work/.github/workflows/agent-release.yml"
git -C "$work" add -A; git -C "$work" -c user.name=t -c user.email=t@t commit -qm "agent only"; git -C "$work" push -q "$DALAN_REPO" main
out=$(bash "$script") || fail "an agent-only merge failed the run"
[ "$(deploys)" = "$before" ] || fail "an agent-only merge built and deployed the site"
grep -q '^Skipped' <<< "$out" || fail "the skip is not in the journal: $out"
: > "$tmp/git.log"
bash "$script" > /dev/null || fail "the run after a skip failed"
grep -q fetch "$tmp/git.log" && fail "a skipped commit was fetched again: $(cat "$tmp/git.log")"
# Rule: OPS-29 SDK merges often include a proposal, a guide and tests outside tests/console.
: > "$DEPLOY_DIR/steps"
mkdir -p "$work/openspec/changes/sdk" "$work/docs" "$work/tests/contract"
echo d > "$work/agent/Dalan.Agent/Updater.cs"
echo plan > "$work/openspec/changes/sdk/proposal.md"
echo guide > "$work/docs/CONSOLE.md"
docs_commit tests/contract/bridge.py "SDK with specs, docs and tests"
git -C "$work" push -q "$DALAN_REPO" main
bash "$script" > /dev/null || fail "the SDK merge failed"
expect_steps "OPS-29 SDK with specs, docs and tests" ""
docs_commit docs/SERVER.md "docs only"
git -C "$work" push -q "$DALAN_REPO" main
bash "$script" > /dev/null || fail "the docs merge failed"
expect_steps "OPS-29 docs only" ""
[ "$failures" = 0 ] || fail "$failures unexpected build sequences"
[ "$(deploys)" = "$before" ] || fail "a skipped merge deployed the site"
[ "$(shown)" = v2.6.1 ] || fail "skipped commits counted as $(shown)"
docs_commit src/Site.cs "site after SDK"; git -C "$work" push -q "$DALAN_REPO" main
bash "$script" > /dev/null || fail "the site commit after the agent failed"
[ "$(deploys)" = $((before + 1)) ] || fail "a commit that changes the site and the agent was not deployed"
[ "$(tail -1 "$DEPLOY_DIR/versions.log")" = v2.7.0 ] || fail "the site version missed skipped commits"
echo "PASS OPS-29 OPS-17 skipped merges count in the next site release"

# Compare each input with a fresh running base. The last move removes a site input.
for file in deploy/tool.sh scripts/tool.sh ui/tokens.css client/src/app.ts docs/UI.md docs/PAGES.md \
            tests/delivery/release_smoke_test.sh tests/delivery/agent_smoke_test.sh unknown docs/moved.md; do
  ln -sfn "$DEPLOY_DIR/releases/$(git -C "$work" rev-parse HEAD | cut -c1-12)" "$DEPLOY_DIR/current"
  if [ "$file" = docs/moved.md ]; then
    git -C "$work" mv src/Site.cs "$file"
  else
    mkdir -p "$work/$(dirname "$file")"
    echo "# changed" >> "$work/$file"
  fi
  git -C "$work" add -A; git -C "$work" -c user.name=t -c user.email=t@t commit -qm "$file"
  git -C "$work" push -q "$DALAN_REPO" main
  bash "$script" > /dev/null || fail "deploy failed for $file"
  [ -d "$DEPLOY_DIR/releases/$(git -C "$work" rev-parse HEAD | cut -c1-12)" ] || fail "skipped $file"
done
echo "PASS OPS-29 site inputs, unknown files and moves out of the site build the site"
