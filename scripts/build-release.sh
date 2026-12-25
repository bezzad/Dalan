#!/usr/bin/env bash
# Build and check one full release: the server (DEL-03), the client tests, and the Linux agent in agent/ (AGT-10),
# or in agent-v3/ when agent/VERSION is 3 or higher (DEL-25): the old download door never gets a 3.x.
# Used by deploy/pull-deploy.sh on the server (OPS-16) and by hand on the owner's computer.
# Usage: scripts/build-release.sh <output-folder>
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
out="${1:?output folder is required}"
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT

bash "$root/scripts/publish.sh" "$out"
(cd "$root/client" && npm run check && npm test)
bash "$root/tests/delivery/release_smoke_test.sh" "$out"
bash "$root/tests/delivery/agent_smoke_test.sh" "$work/agent" linux-x64
folder=agent; [ "$(tr -d ' \n' < "$root/agent/VERSION" | cut -d. -f1)" -lt 3 ] || folder=agent-v3
mkdir -p "$out/$folder"
mv "$work/agent/dalan" "$out/$folder/dalan-linux-x64"
