#!/usr/bin/env bash
# DEL-15: puts the signed agent files of an agent release in the agent folder of the server's running release
# (Sites:AgentFolder, AGT-10). DEL-25: a release of 3 or higher goes in agent-v3, the second download door (AGT-40), any
# other in agent; the version in the signed manifest decides, and the other folder is not touched.
# The site is not restarted: it reads manifest.json on each request. The server's own build (OPS-16) keeps
# these files in every new release (DEL-11). It waits while the server builds (pull.lock).
# Run by .github/workflows/agent-release.yml; it never reaches GitHub itself.
#
# Usage: deploy/agent-deploy.sh <folder with the dalan-* files, manifest.json and manifest.sig>
#
# Settings (environment):
#   DEPLOY_HOST   user@host, or "local" to run on this machine (used by tests)
#   DEPLOY_DIR    default /opt/dalan
#   LOCK_WAIT     default 1200: seconds to wait for a server build to end
#   SSH_TRIES     default 5, SSH_TIMEOUT default 30, SSH_WAIT default 5 (as deploy.sh, DEL-07)
set -euo pipefail
source="${1:?agent folder}"; source="${source%/}"
[ -f "$source/manifest.json" ] && [ -f "$source/manifest.sig" ] || { echo "No signed manifest in $source; an agent release is always signed (DEL-11)" >&2; exit 1; }
ls "$source"/dalan-* > /dev/null 2>&1 || { echo "No agent file in $source" >&2; exit 1; }
version=$(sed -nE 's/.*"version":"([0-9]+\.[0-9]+\.[0-9]+)".*/\1/p' "$source/manifest.json")
[ -n "$version" ] || { echo "No x.y.z version in $source/manifest.json" >&2; exit 1; }
folder=agent; [ "${version%%.*}" -lt 3 ] || folder=agent-v3
host="${DEPLOY_HOST:?DEPLOY_HOST is required}"
dir="${DEPLOY_DIR:-/opt/dalan}"
tries="${SSH_TRIES:-5}"
timeout="${SSH_TIMEOUT:-30}"

# DEL-07: one SSH connection, opened with a few tries; every command and upload reuses it.
control=$(mktemp -d)
trap '[ "$host" = local ] || ssh -o ControlPath="$control/ssh" -O exit "$host" 2>/dev/null; rm -rf "$control"' EXIT
ssh_options="-o ControlMaster=auto -o ControlPath=$control/ssh -o ControlPersist=600 -o ConnectTimeout=$timeout -o ServerAliveInterval=10 -o ServerAliveCountMax=3"
if [ "$host" != local ]; then
  for try in $(seq "$tries"); do
    # shellcheck disable=SC2086
    ssh $ssh_options "$host" true && break
    [ "$try" -lt "$tries" ] || { echo "No SSH connection to $host after $tries tries" >&2; exit 1; }
    echo "SSH try $try failed; trying again" >&2
    sleep "${SSH_WAIT:-5}"
  done
fi
# shellcheck disable=SC2086
on_server() { if [ "$host" = local ]; then bash -s -- "$@"; else ssh $ssh_options "$host" bash -s -- "$@"; fi; }

echo "Uploading the agent files"
target="$dir/agent-upload"; [ "$host" = local ] || target="$host:$target"
on_server "$dir" <<'SH'
mkdir -p "$1/agent-upload"
SH
rsync -a --checksum --compress --delete -e "ssh $ssh_options" "$source/" "$target/"

# The new folder is made next to the old one and takes its place; files are never changed in place, because a
# release shares unchanged files with the one before it (hard links, DEL-04).
on_server "$dir" "${LOCK_WAIT:-1200}" "$folder" "$version" <<'SH'
set -euo pipefail
dir="$1"
exec 9>"$dir/pull.lock"
flock -w "$2" 9 || { echo "The server build did not end in $2 seconds" >&2; exit 1; }
release=$(readlink -f "$dir/current")
[ -d "$release" ] || { echo "No running release in $dir" >&2; exit 1; }
agent="$release/$3"
rm -rf "$agent.new" "$agent.old"
cp -a "$dir/agent-upload" "$agent.new"
chmod 755 "$agent.new"/dalan-*
[ ! -e "$agent" ] || mv "$agent" "$agent.old"
mv "$agent.new" "$agent"
rm -rf "$agent.old" "$dir/agent-upload"
echo "Agent $4 is in $agent"
SH
