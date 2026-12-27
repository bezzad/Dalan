#!/usr/bin/env bash
# Build and check the site (DEL-03) and, when needed, the Linux agent (AGT-10).
# Used by deploy/pull-deploy.sh on the server (OPS-16) and by hand on the owner's computer.
# Usage: scripts/build-release.sh <output-folder> [current-release]
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
out="${1:?output folder is required}"

bash "$root/scripts/publish.sh" "$out"
(cd "$root/client" && npm run check && npm test)
bash "$root/tests/delivery/release_smoke_test.sh" "$out"

# DEL-25: pull-deploy copies both doors under the same lock. Only the selected door can supply this build.
folder=agent; [ "$(tr -d ' \n' < "$root/agent/VERSION" | cut -d. -f1)" -lt 3 ] || folder=agent-v3
if [ -n "${2:-}" ] && [ -f "$2/$folder/manifest.json" ] && [ -f "$2/$folder/manifest.sig" ] && [ -f "$2/$folder/dalan-linux-x64" ]; then
  echo "Reusing signed downloads from $folder"
  exit 0
fi

work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
bash "$root/tests/delivery/agent_smoke_test.sh" "$work/agent" linux-x64
mkdir -p "$out/$folder"
mv "$work/agent/dalan" "$out/$folder/dalan-linux-x64"
