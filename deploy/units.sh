#!/usr/bin/env bash
# OPS-27: Dalan's own units and root tools reach the server with each deploy, with no install.sh run.
# pull-deploy.sh (user deploy) copies them from the deployed commit to /opt/dalan/staged and writes its stamp;
# dalan-units.path then runs this as root. Only the names below are taken, only regular files (never a link), and
# only units this server already has: a new unit still needs install.sh (it may need setup, like a key or a domain).
# Changed units: daemon-reload, then dalan and caddy restart, an enabled timer, path or socket restarts. Messages: journalctl -u dalan-units.
#
# Settings (environment): DALAN_ROOT and SYSTEMCTL are for tests only.
set -euo pipefail
root="${DALAN_ROOT:-}"
systemctl="${SYSTEMCTL:-systemctl}"
staged="$root/opt/dalan/staged"
units="$root/etc/systemd/system"
tools="$root/opt/dalan/tools"
unit_names="dalan.service dalan-icon.socket dalan-icon@.service caddy.service dalan-backup.service dalan-backup.timer dalan-backup.path dalan-restore.path
  dalan-restore.service dalan-prune.path dalan-prune.service dalan-cert.service dalan-cert.timer dalan-pull.service
  dalan-pull.timer dalan-units.path dalan-units.service"
tool_names="backup.sh restore.sh prune.sh drill.sh wildcard-cert.sh pull-deploy.sh units.sh"

tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
# take <name>: a root copy of the staged file, so it cannot change between the check and the install. False when
# there is none, or it is a link or not a regular file, or bigger than 64 KB.
take() {
  local file="$staged/$1"
  [ -f "$file" ] && [ ! -L "$file" ] && [ "$(stat -c %s "$file")" -le 65536 ] && cp "$file" "$tmp/$1"
}

changed=()
for name in $unit_names; do
  take "$name" || continue
  if [ ! -f "$units/$name" ]; then echo "New unit $name is not installed: run install.sh to add it"; continue; fi
  cmp -s "$tmp/$name" "$units/$name" && continue
  install -m 644 "$tmp/$name" "$units/$name"
  changed+=("$name")
  echo "Updated $name"
done
for name in $tool_names; do
  take "$name" || continue
  [ -f "$tools/$name" ] || continue # wildcard-cert.sh only where the certificate is set up
  cmp -s "$tmp/$name" "$tools/$name" && continue
  install -m 755 "$tmp/$name" "$tools/$name"
  echo "Updated tools/$name"
done

[ "${#changed[@]}" -gt 0 ] || exit 0
$systemctl daemon-reload
for name in "${changed[@]}"; do
  case "$name" in
    dalan.service | caddy.service) $systemctl try-restart "$name" ;;
    *.timer | *.path | *.socket) if $systemctl is-enabled --quiet "$name"; then $systemctl restart "$name"; fi ;;
  esac
done
