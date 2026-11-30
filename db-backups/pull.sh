#!/usr/bin/env bash
# A fresh backup of the Dalan server (OPS-11), copied into this folder; prints its path on the last line.
# The archives here hold every secret of the server: git ignores them (.gitignore), only this script is in the repository.
# Usage: bash db-backups/pull.sh     Another server: DALAN_SERVER=root@<server> bash db-backups/pull.sh
set -euo pipefail
server="${DALAN_SERVER:-root@95.38.185.233}"
dir="$(cd "$(dirname "$0")" && pwd)"
f=$(ssh -o BatchMode=yes "$server" '/opt/dalan/tools/backup.sh >/dev/null && ls -t /var/backups/dalan/dalan-*.tar.gz | head -n 1')
scp -q -o BatchMode=yes "$server:$f" "$dir/"
echo "$dir/$(basename "$f")"
