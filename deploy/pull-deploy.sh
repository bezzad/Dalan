#!/usr/bin/env bash
# OPS-16: the server takes main from GitHub, builds it and deploys it with rollback (deploy.sh).
# dalan-pull.timer runs it every minute as the user deploy. Each run first asks GitHub only for refs/heads/main
# (git ls-remote, small); only a new commit is fetched and built, once: a commit that is already a release,
# or that failed to build or deploy before, is skipped. A failed ls-remote or fetch is tried again on the next run.
# Messages go to the journal: journalctl -u dalan-pull.
#
# Settings (environment):
#   DEPLOY_DIR   default /opt/dalan
#   DALAN_REPO   default git@github.com:bezzad/Dalan.git (read-only deploy key, ~/.ssh/config from setup.sh)
# Only main is ever built: no setting names another branch.
set -euo pipefail
dir="${DEPLOY_DIR:-/opt/dalan}"
repo="${DALAN_REPO:-git@github.com:bezzad/Dalan.git}"
ref=refs/heads/main
src="$dir/src"
# OPS-23: no build server stays in memory after the build (MSBuild nodes, the MSBuild server, the compiler server).
# Here, not in dalan-pull.service, so it reaches the server with the next build, without install.sh.
export MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 UseSharedCompilation=false

# One run at a time; a run that finds another one running just stops.
exec 9>"$dir/pull.lock"
flock -n 9 || exit 0

# GitHub may be slow or cut from Iran: three tries, then the next timer run. RETRY_WAITS is for tests.
retry() { for wait in ${RETRY_WAITS:-10 30 0}; do timeout 300 "$@" && return 0; sleep "$wait"; done; return 1; }
sha=$(retry git ls-remote --exit-code "$repo" "$ref" | cut -f1)
version="${sha::12}"
[ ! -d "$dir/releases/$version" ] || exit 0
[ "$(cat "$dir/pull-failed" 2>/dev/null)" != "$version" ] || exit 0
[ "$(cat "$dir/pull-skipped" 2>/dev/null)" != "$version" ] || exit 0
give_up() { echo "$version" > "$dir/pull-failed"; echo "$1 of $version failed; it is not tried again. The server keeps the running release." >&2; exit 1; }

echo "Building $version"
# Only main comes into the server's copy, never the other branches.
[ -d "$src/.git" ] || git init --quiet "$src"
retry git -C "$src" fetch --quiet --no-tags "$repo" "$ref"
git -C "$src" checkout --quiet --force --detach "$sha"
# OPS-16: the copy setup installed only fetches; the steps below come from the commit being built, so a change here reaches the server.
if [ -z "${DALAN_PULL_INNER:-}" ] && [ -f "$src/deploy/pull-deploy.sh" ] && ! cmp -s "$0" "$src/deploy/pull-deploy.sh"; then
  exec env DALAN_PULL_INNER=1 bash "$src/deploy/pull-deploy.sh"
fi
# OPS-29: compare with the running release so the next site build includes every skipped merge.
# A rename out of the site must show the removed input too.
running=$(basename "$(readlink -f "$dir/current" 2>/dev/null || true)")
if base=$(git -C "$src" rev-parse -q --verify "$running^{commit}" 2>/dev/null) &&
   git -C "$src" merge-base --is-ancestor "$base" "$sha"; then
  changed=$(git -C "$src" -c core.quotePath=false diff --no-renames --name-only "$base" "$sha")
  if [ -n "$changed" ] && ! grep -qvE '^(agent|tests|docs|openspec|\.github)/' <<< "$changed" &&
     ! grep -qxE 'docs/(UI|PAGES)\.md|tests/delivery/(release|agent)_smoke_test\.sh' <<< "$changed"; then
    echo "$version" > "$dir/pull-skipped"
    echo "Skipped $version: no site inputs changed; the site stays ${running}"
    exit 0
  fi
fi
out="$dir/build"
rm -rf "$out"
# build-release.sh smoke-tests /health before the switch; deploy.sh checks /ready after it and rolls back.
bash "$src/scripts/build-release.sh" "$out" "$dir/current" || give_up "Build"

# Agent files this server cannot build (Windows, from a manual CI run, DEL-08) stay from the running release.
# DEL-11: after a signed release every agent file stays, so the files always match their signed manifest.
# Only files: a folder left in the running agent folder (a wrong upload) must not stop every build.
# DEL-25: the same for each download door (AGT-40): agent, and agent-v3 once it has a release.
for folder in agent agent-v3; do
  signed=false; [ -f "$dir/current/$folder/manifest.json" ] && signed=true
  for file in "$dir/current/$folder/"*; do
    if [ -f "$file" ] && { $signed || [ ! -e "$out/$folder/$(basename "$file")" ]; }; then mkdir -p "$out/$folder" && cp -f "$file" "$out/$folder/"; fi
  done
done
# OPS-17: the shown version is v<main from VERSION>.<major: code commits>.<revision: docs-only commits> (deploy/version.sh),
# so every update counts up; the owner raises VERSION for a bigger step. The release folder keeps the sha name.
shown=$(bash "$src/deploy/version.sh" "$src" "$sha")
DEPLOY_HOST=local DEPLOY_DIR="$dir" bash "$src/deploy/deploy.sh" "$out" "$version" "$shown" || give_up "Deploy"
# OPS-27: this commit's units and root tools, for dalan-units.path (root) to put in place; the stamp starts it.
mkdir -p "$dir/staged"
for file in "$src"/deploy/*.service "$src"/deploy/*.socket "$src"/deploy/*.timer "$src"/deploy/*.path "$src"/deploy/*.sh; do
  if [ -f "$file" ] && [ ! -L "$file" ]; then cp -f "$file" "$dir/staged/"; fi
done
echo "$version" > "$dir/staged/stamp"
rm -rf "$out"
