#!/usr/bin/env bash
# Rule: SEC-18
set -euo pipefail
deploy="$(cd "$(dirname "$0")/../.." && pwd)/deploy"
fail() { echo "FAIL: $*"; exit 1; }
for line in Accept=yes SocketMode=0660 SocketGroup=dalan MaxConnections=4 ListenStream=/run/dalan-icon/convert.sock; do
  grep -Fxq "$line" "$deploy/dalan-icon.socket" || fail "icon socket missing $line"
done
service="$deploy/dalan-icon@.service"
for line in 'ExecStart=/usr/bin/rsvg-convert --format=png' StandardInput=socket StandardOutput=socket DynamicUser=yes PrivateNetwork=yes \
  RestrictAddressFamilies=AF_UNIX PrivateDevices=yes PrivateTmp=yes ProtectSystem=strict ProtectHome=yes ProtectProc=invisible \
  NoNewPrivileges=yes CapabilityBoundingSet= SystemCallArchitectures=native SystemCallFilter=@system-service SystemCallFilter=~@privileged \
  MemoryDenyWriteExecute=yes RestrictNamespaces=yes LimitCPU=4 LimitCORE=0 RuntimeMaxSec=5 MemoryMax=256M MemorySwapMax=0 TasksMax=16; do
  grep -Fxq "$line" "$service" || fail "icon converter missing $line"
done
for dir in /etc/dalan /var/lib/dalan /var/backups/dalan /opt/dalan; do
  grep '^InaccessiblePaths=' "$service" | grep -qF -- "-$dir" || fail "converter can see $dir"
done
echo "PASS SEC-18 converter has a fixed command, private socket, isolation and limits"

# Only on an ephemeral Actions runner. Never replace a developer's installed units.
[ "${GITHUB_ACTIONS:-}" = true ] && [ "${RUNNER_ENVIRONMENT:-}" = github-hosted ] || exit 0
sudo apt-get update -q
sudo apt-get install -y librsvg2-bin
sudo groupadd --system dalan
sudo install -m 644 "$deploy/dalan-icon.socket" "$service" /run/systemd/system/
sudo systemctl daemon-reload
sudo systemctl start dalan-icon.socket
trap 'sudo systemctl stop dalan-icon.socket' EXIT
sudo runuser -u nobody -g dalan -- python3 - <<'PY'
import grp, os, socket, time

path = "/run/dalan-icon/convert.sock"
assert os.geteuid() != 0 and os.getegid() == os.stat(path).st_gid == grp.getgrnam("dalan").gr_gid
assert os.stat(path).st_mode & 0o777 == 0o660

def connect():
    client = socket.socket(socket.AF_UNIX)
    client.settimeout(6)
    client.connect(path)
    return client

def draw(body="", size=16):
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}"><rect width="{size}" height="{size}"/>{body}</svg>'
    with connect() as client:
        client.sendall(svg.encode())
        client.shutdown(socket.SHUT_WR)
        return client.makefile("rb").read(65536)

png = draw()
assert png.startswith(b"\x89PNG\r\n\x1a\n"), "no picture from real unit"
with socket.socket() as observer:
    observer.bind(("127.0.0.1", 0))
    observer.listen()
    port = observer.getsockname()[1]
    for url in ["file:///etc/passwd", f"http://127.0.0.1:{port}/picture"]:
        assert draw(f'<image href="{url}" width="16" height="16"/>') == png
    observer.setblocking(False)
    try:
        observer.accept()
        raise AssertionError("converter opened a connection")
    except BlockingIOError:
        pass

# Even a client that never finishes sending cannot hold a process open.
with connect() as client:
    start = time.monotonic()
    client.sendall(b"<svg")
    assert not client.recv(1)
    assert 4 < time.monotonic() - start < 6
# A surface needing over a gigabyte cannot exhaust the runner.
assert not draw(size=20000)
assert draw() == png
print("PASS SEC-18 real socket, isolation, resource limits and recovery")
PY
