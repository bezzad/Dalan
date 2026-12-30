#!/usr/bin/env bash
# Rule: OPS-27
# deploy/units.sh in a fake root folder, with a fake systemctl that writes each call down.
set -euo pipefail
script="$(cd "$(dirname "$0")/../.." && pwd)/deploy/units.sh"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
root="$tmp/root"; staged="$root/opt/dalan/staged"; units="$root/etc/systemd/system"; tools="$root/opt/dalan/tools"
mkdir -p "$staged" "$units" "$tools" "$tmp/bin"
cat > "$tmp/bin/systemctl" <<SH
#!/bin/bash
echo "\$*" >> "$tmp/systemctl.log"
[ "\$1 \$2" != "is-enabled --quiet" ] || [ "\$3" = dalan-backup.timer ] || [ "\$3" = dalan-icon.socket ]
SH
chmod +x "$tmp/bin/systemctl"
export DALAN_ROOT="$root" SYSTEMCTL="$tmp/bin/systemctl"
run() { : > "$tmp/systemctl.log"; bash "$script" > "$tmp/out.log" || fail "units.sh failed: $(cat "$tmp/out.log")"; }

for name in dalan.service dalan-backup.timer dalan-prune.path dalan-units.service; do echo "old $name" > "$units/$name"; done
echo "old" > "$tools/prune.sh"; chmod 755 "$tools/prune.sh"
for name in dalan.service dalan-backup.timer dalan-prune.path dalan-units.service; do echo "new $name" > "$staged/$name"; done
echo "new" > "$staged/prune.sh"
run
for name in dalan.service dalan-backup.timer dalan-prune.path dalan-units.service; do
  [ "$(cat "$units/$name")" = "new $name" ] || fail "$name not updated"
done
[ "$(cat "$tools/prune.sh")" = new ] && [ "$(stat -c %a "$tools/prune.sh")" = 755 ] || fail "prune.sh not updated as 755"
head -n 1 "$tmp/systemctl.log" | grep -qx daemon-reload || fail "no daemon-reload first: $(cat "$tmp/systemctl.log")"
grep -qx 'try-restart dalan.service' "$tmp/systemctl.log" || fail "dalan not restarted"
grep -qx 'restart dalan-backup.timer' "$tmp/systemctl.log" || fail "the enabled timer not restarted"
! grep -qx 'restart dalan-prune.path' "$tmp/systemctl.log" || fail "a path that is not enabled was started"
! grep -q 'dalan-units.service' <(grep -v is-enabled "$tmp/systemctl.log") || fail "a oneshot service was started"
echo "PASS OPS-27 changed units and tools are put in place, then reloaded and restarted"

run
[ ! -s "$tmp/systemctl.log" ] || fail "nothing changed, yet systemctl ran: $(cat "$tmp/systemctl.log")"
echo "PASS OPS-27 the same units again change nothing"

echo "new" > "$staged/dalan-cert.timer"
echo "evil" > "$staged/evil.service"
echo "x" > "$tmp/secret"; rm "$staged/dalan.service"; ln -s "$tmp/secret" "$staged/dalan.service"
head -c 70000 /dev/zero > "$staged/dalan-prune.path"
run
[ ! -e "$units/dalan-cert.timer" ] || fail "a new unit was installed"
grep -q 'dalan-cert.timer is not installed: run install.sh' "$tmp/out.log" || fail "the new unit is not named"
[ ! -e "$units/evil.service" ] || fail "a name outside the list was installed"
[ "$(cat "$units/dalan.service")" = "new dalan.service" ] || fail "a link was followed"
[ "$(cat "$units/dalan-prune.path")" = "new dalan-prune.path" ] || fail "a file over 64 KB was taken"
echo "PASS OPS-27 only listed names, only units already installed, never a link or a big file"

# Rule: OPS-30
for name in dalan-icon.socket dalan-icon@.service; do
  echo old > "$units/$name"
  echo new > "$staged/$name"
done
run
for name in dalan-icon.socket dalan-icon@.service; do
  cmp -s "$units/$name" "$staged/$name" || fail "$name not updated"
done
grep -qx 'daemon-reload' "$tmp/systemctl.log" || fail "changed converter did not reload systemd"
grep -qx 'restart dalan-icon.socket' "$tmp/systemctl.log" || fail "icon socket not restarted"
! grep -qE 'restart (dalan.service|dalan-icon@.service)' "$tmp/systemctl.log" || fail "restarted a service for an icon change"
echo "PASS OPS-30 updated converter units and restarted the socket only"
