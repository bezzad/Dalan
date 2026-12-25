#!/usr/bin/env bash
# Rule: DEL-15
# Rule: DEL-16
# Rule: DEL-25
# deploy/agent-deploy.sh with a fake server folder, and the agent's own version from deploy/version.sh.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
script="$root/deploy/agent-deploy.sh"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
export DEPLOY_HOST=local DEPLOY_DIR="$tmp/server" LOCK_WAIT=2

# A running release that shares its old agent file with the release before it (a hard link, DEL-04).
mkdir -p "$tmp/server/releases/a/agent" "$tmp/server/releases/b" "$tmp/files"
echo old > "$tmp/server/releases/a/agent/dalan-linux-x64"
echo own > "$tmp/server/releases/a/agent/dalan-stale"
cp -al "$tmp/server/releases/a/agent" "$tmp/server/releases/b/agent"
echo site > "$tmp/server/releases/b/Dalan.Host"
ln -s "$tmp/server/releases/b" "$tmp/server/current"

# Not signed: nothing changes.
echo new > "$tmp/files/dalan-linux-x64"
bash "$script" "$tmp/files" > /dev/null 2>&1 && fail "unsigned files were sent"
grep -qx old "$tmp/server/releases/b/agent/dalan-linux-x64" || fail "unsigned files changed the server"

echo new-mac > "$tmp/files/dalan-macos-arm64"
echo '{"version":"2.4.0","files":{}}' > "$tmp/files/manifest.json"
echo sig > "$tmp/files/manifest.sig"
out=$(bash "$script" "$tmp/files") || fail "agent deploy failed: $out"
agent="$tmp/server/releases/b/agent"
[ "$(ls "$agent" | tr '\n' ' ')" = "dalan-linux-x64 dalan-macos-arm64 manifest.json manifest.sig " ] || fail "agent folder: $(ls "$agent")"
grep -qx new "$agent/dalan-linux-x64" || fail "the agent file was not replaced"
[ -x "$agent/dalan-macos-arm64" ] || fail "the agent file is not executable"
grep -qx old "$tmp/server/releases/a/agent/dalan-linux-x64" || fail "the release before changed (a file was changed in place)"
grep -qx site "$tmp/server/releases/b/Dalan.Host" || fail "the site changed"
grep -q 'Agent 2.4.0' <<< "$out" || fail "it does not say the version: $out"
[ ! -e "$tmp/server/agent-upload" ] || fail "the upload folder stays"
echo "PASS DEL-15 the signed agent files replace the running release's agent folder, and nothing else"

# DEL-25: a release of 3 or higher has a folder of its own; each door's release leaves the other one alone.
release="$tmp/server/releases/b"
(cd "$release/agent" && sha256sum ./*) > "$tmp/old.sums"
mkdir "$tmp/files3"; echo slim > "$tmp/files3/dalan-linux-x64"; echo sig3 > "$tmp/files3/manifest.sig"
echo '{"version":"3.0.0","files":{}}' > "$tmp/files3/manifest.json"
bash "$script" "$tmp/files3" > /dev/null || fail "a 3.x release failed"
grep -qx slim "$release/agent-v3/dalan-linux-x64" 2>/dev/null || fail "3.0.0 is not in agent-v3"
(cd "$release/agent" && sha256sum --quiet -c "$tmp/old.sums" && [ "$(ls | wc -l)" = 4 ]) || fail "a 3.x release changed the old door"
bash "$script" "$tmp/files" > /dev/null || fail "a 2.x release after 3.0.0 failed"
grep -qx slim "$release/agent-v3/dalan-linux-x64" || fail "a 2.x release changed the v3 door"
for version in 3 v3.0.0 '' latest; do
  echo "{\"version\":\"$version\",\"files\":{}}" > "$tmp/files3/manifest.json"
  bash "$script" "$tmp/files3" > /dev/null 2>&1 && fail "a manifest with version '$version' was sent"
done
(cd "$release/agent" && sha256sum --quiet -c "$tmp/old.sums") || fail "a manifest with no version changed the old door"
echo "PASS DEL-25 a 3.x release goes in agent-v3, any other in agent, and neither touches the other"

# It waits while the server builds (pull.lock), and gives up after LOCK_WAIT.
exec 8>"$tmp/server/pull.lock"; flock 8
LOCK_WAIT=1 bash "$script" "$tmp/files" > /dev/null 2>&1 && fail "it did not wait for the server build"
flock -u 8
echo "PASS DEL-15 it waits for the server build"

# The workflow: it starts from a merge that changes the agent, only on main, and tags agent-v<version>.
workflow="$root/.github/workflows/agent-release.yml"
grep -qF "      - 'agent/**'" "$workflow" && grep -qF "      - '!agent/**/*.md'" "$workflow" || fail "agent-release does not start on an agent change"
grep -qF "    branches: [main]" "$workflow" || fail "agent-release starts on another branch"
grep -qF "if: github.ref == 'refs/heads/main'" "$workflow" || fail "agent-release runs by hand on another branch"
grep -qF 'bash deploy/agent-deploy.sh agent' "$workflow" || fail "agent-release does not put the files on the server"
grep -qF 'TAG: agent-v${{ needs.plan.outputs.version }}' "$workflow" || fail "agent-release does not tag the version"
grep -qE 'deploy/deploy\.sh|publish\.sh' "$workflow" && fail "agent-release builds or deploys the site"
grep -qF 'echo "Tag $TAG is already there"' "$workflow" || fail "a release again with the same version fails on its tag"
echo "PASS DEL-15 agent-release starts on an agent change, puts the files on the server and tags them"

# DEL-16: the agent's version counts only the agent's own code commits since agent/VERSION changed.
repo="$tmp/repo"; git init -q -b main "$repo"
commit() { for f in "$@"; do mkdir -p "$repo/$(dirname "$f")"; echo "$RANDOM" >> "$repo/$f"; done
  git -C "$repo" add -A && git -C "$repo" -c user.email=t@t -c user.name=t commit -qm c; }
agent() { bash "$root/deploy/version.sh" "$repo" HEAD agent; }
site() { bash "$root/deploy/version.sh" "$repo" HEAD; }
echo 1.1 > "$repo/VERSION"; commit agent/Program.cs
mkdir -p "$repo/agent" && echo 2 > "$repo/agent/VERSION" && git -C "$repo" add -A && git -C "$repo" -c user.email=t@t -c user.name=t commit -qm v
[ "$(agent)" = v2.0.0 ] || fail "a new agent/VERSION gives $(agent), want v2.0.0"
before=$(site); commit client/src/app.ts
[ "$(agent)" = v2.0.0 ] || fail "a site commit changed the agent's version to $(agent)"
[ "$(site)" != "$before" ] || fail "a site commit did not count up the site's version"
commit agent/README.md
[ "$(agent)" = v2.0.0 ] || fail "a docs commit of the agent changed its version to $(agent)"
commit agent/Program.cs client/src/app.ts
[ "$(agent)" = v2.1.0 ] || fail "an agent commit gives $(agent), want v2.1.0"
[ "$(cat "$root/agent/VERSION")" -ge 2 ] || fail "agent/VERSION must stay above the old 1.x agents"
echo "PASS DEL-16 the agent has its own version"
