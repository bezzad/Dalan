#!/usr/bin/env bash
# Rule: OPS-06
# Rule: SEC-10
# Rule: OPS-15
# Rule: OPS-18
# Rule: OPS-22
# Runs deploy/Caddyfile with a stub upstream. Needs the caddy binary on PATH.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
fail() { echo "FAIL: $*"; exit 1; }
command -v caddy >/dev/null || fail "caddy is not installed"

tmp=$(mktemp -d)
cleanup() { kill "${upstream:-}" "${proxy:-}" 2>/dev/null || true; rm -rf "$tmp"; }
trap cleanup EXIT

# The stub upstream answers every path with the X-Forwarded-For header it got.
# OPS-22: its /ready answers 503 while the file "notready" is there; every other request it gets is written to served.log.
cat > "$tmp/upstream.py" <<'PY'
from http.server import BaseHTTPRequestHandler, HTTPServer

import os, sys

class Echo(BaseHTTPRequestHandler):
    def answer(self, code, body=b""):
        self.send_response(code)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path == "/ready":
            self.answer(503 if os.path.exists(os.path.join(sys.argv[1], "notready")) else 200)
            return
        # SITE-17 stub: write down each certificate question and say no.
        if self.path.startswith("/api/sites/tls"):
            with open(os.path.join(sys.argv[1], "asked.log"), "a") as asked:
                asked.write(self.path + "\n")
            self.answer(404)
            return
        with open(os.path.join(sys.argv[1], "served.log"), "a") as served:
            served.write(self.command + " " + self.path + "\n")
        self.answer(200, ",".join(self.headers.get_all("X-Forwarded-For") or []).encode())

    def do_POST(self):
        self.rfile.read(int(self.headers.get("Content-Length") or 0))
        self.do_GET()

    def log_message(self, *args):
        pass

HTTPServer.allow_reuse_address = True
HTTPServer(("127.0.0.1", 18081), Echo).serve_forever()
PY
start_upstream() {
  python3 "$tmp/upstream.py" "$tmp" & upstream=$!
  for _ in $(seq 50); do curl -s -o /dev/null http://127.0.0.1:18081/ready && return; sleep 0.1; done
  fail "the stub upstream did not start"
}
start_upstream

# The Caddyfile runs from a fake /etc/caddy, where wildcard-cert.sh writes wildcard.caddy (OPS-18). At first there is none.
server="$tmp/root"; mkdir -p "$server/etc/caddy" "$server/etc/dalan" "$server/var/lib/dalan-cert/certificates"
# The domains as setup.sh writes them; the deploy hook reads them to check the config (caddy validate).
# DALAN_CADDY_ADMIN: the admin socket, in the test folder instead of /run/caddy (OPS-18 reload).
printf 'DALAN_SITE_DOMAIN=http://localhost:18080\nDALAN_API_DOMAIN=http://127.0.0.1:18080\nDALAN_TUNNEL_DOMAIN=http://tunnel.localhost:18080\nDALAN_UPSTREAM=127.0.0.1:18081\nDALAN_HTTP_PORT=18082\nDALAN_HTTPS_PORT=18443\nDALAN_CADDY_ADMIN=%s\n' \
  "$tmp/admin.sock" > "$server/etc/dalan/domains.env"
cp "$root/deploy/Caddyfile" "$server/etc/caddy/Caddyfile"
start_caddy() {
  # Like caddy.service: the domains come from domains.env. The background shell becomes Caddy (exec), so $proxy is Caddy.
  { set -a; . "$server/etc/dalan/domains.env"; set +a
    exec caddy run --config "$server/etc/caddy/Caddyfile" --adapter caddyfile >"$tmp/caddy.log" 2>&1; } & proxy=$!
  # Wait for a 200: Caddy may answer 502 before the stub upstream listens.
  for _ in $(seq 50); do curl -fs -o /dev/null http://127.0.0.1:18080/ && break; sleep 0.2; done
  kill -0 "$proxy" 2>/dev/null || { cat "$tmp/caddy.log"; fail "Caddy did not start"; }
}
start_caddy

[ "$(curl -s -o /dev/null -w '%{http_code}' http://127.0.0.1:18080/)" = 200 ] || fail "proxy does not forward normal paths"
for probe in /health /ready /api/sites/tls; do
  code=$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:18080$probe")
  [ "$code" = 404 ] || fail "$probe through the proxy gave $code, want 404"
done
echo "PASS OPS-06 probes are private"

# The client fakes the header; the upstream must get only the client's real address and port.
got=$(curl -s -H 'X-Forwarded-For: 9.9.9.9' -w ' %{local_port}' http://127.0.0.1:18080/)
[ "${got% *}" = "127.0.0.1:${got#* }" ] || fail "upstream got X-Forwarded-For '${got% *}', want '127.0.0.1:${got#* }'"
echo "PASS SEC-10 front proxy sends the real address and port"

[ "$(curl -s -o /dev/null -w '%{http_code}' --resolve tunnel.localhost:18080:127.0.0.1 http://tunnel.localhost:18080/)" = 200 ] \
  || fail "proxy does not forward the tunnel host"

# OPS-15: any other HTTPS host asks Dalan before Caddy gets a certificate; Dalan said no, so the handshake fails.
curl -s -k --noproxy "*" -o /dev/null --max-time 10 --resolve shop.sites.test:18443:127.0.0.1 https://shop.sites.test:18443/ \
  && fail "a host Dalan did not allow got a certificate"
grep -qx '/api/sites/tls?domain=shop.sites.test' "$tmp/asked.log" || fail "Caddy did not ask Dalan about shop.sites.test"
echo "PASS OPS-15 tunnel host is served and a site host gets a certificate only when Dalan allows it"
echo "PASS OPS-18 no wildcard certificate yet: the import matches no file and Caddy starts"

# Rule: OPS-18 a new site in a shutdown: the wildcard certificate, and no certificate authority or ask
# Rule: OPS-18 reload without downtime: the same Caddy serves the new certificate and no request in between fails
# A self-signed certificate for *.sites.test where lego keeps it; the real deploy hook copies it and writes the block.
new_cert() {
  openssl req -x509 -newkey ec -pkeyopt ec_paramgen_curve:P-256 -nodes -days 2 -subj "/CN=*.sites.test/O=$1" \
    -addext 'subjectAltName=DNS:*.sites.test' -keyout "$server/var/lib/dalan-cert/certificates/_.sites.test.key" \
    -out "$server/var/lib/dalan-cert/certificates/_.sites.test.crt" 2>/dev/null
  cp "$server/var/lib/dalan-cert/certificates/_.sites.test.crt" "$tmp/ca-$1.crt"
}
# The fake systemctl does what caddy.service's ExecReload does: a reload on the admin socket.
mkdir "$tmp/bin"
cat > "$tmp/bin/systemctl" <<SH
#!/bin/bash
echo "systemctl \$*" >> "$tmp/hook.log"
[ "\$*" = "reload-or-restart caddy.service" ] || exit 0
set -a; . "$server/etc/dalan/domains.env"; set +a
exec caddy reload --config "$server/etc/caddy/Caddyfile" --adapter caddyfile --address "unix/\$DALAN_CADDY_ADMIN" --force
SH
printf '#!/bin/sh\n' > "$tmp/bin/chgrp"
chmod +x "$tmp/bin"/*
hook() { PATH="$tmp/bin:$PATH" DALAN_ROOT="$server" bash "$root/deploy/wildcard-cert.sh" hook sites.test > "$tmp/hook.out" 2>&1 \
  || { cat "$tmp/hook.out" "$tmp/caddy.log"; fail "deploy hook failed"; }; }
# Which certificate a new site host gets: its organization names it ("" when the handshake fails).
served() { echo | openssl s_client -connect 127.0.0.1:18443 -servername new.sites.test 2>/dev/null | openssl x509 -noout -subject 2>/dev/null \
  | sed -n 's/.*O *= *\([a-z]*\).*/\1/p'; }
# Requests that run the whole time. One cut at the reload instant is tried once more at once, as a browser does; one
# that fails again writes a line with curl's error code (OPS-18).
get() { curl -s -o /dev/null -k --noproxy "*" --max-time 5 --resolve new.sites.test:18443:127.0.0.1 https://new.sites.test:18443/; }
probe() { while [ ! -f "$tmp/stop" ]; do get && echo ok >> "$tmp/ok.log" || { get && echo ok >> "$tmp/ok.log" || echo "curl exit $?" >> "$tmp/failed.log"; }; done; }

new_cert first
: > "$tmp/asked.log"
hook
grep -qx 'systemctl reload-or-restart caddy.service' "$tmp/hook.log" || fail "the hook does not reload Caddy: $(cat "$tmp/hook.log")"
grep -q 'systemctl restart' "$tmp/hook.log" && fail "the hook restarts Caddy"
[ "$(served)" = first ] || { cat "$tmp/caddy.log"; fail "after the reload Caddy does not serve the wildcard certificate"; }
got=$(curl -s --noproxy "*" --max-time 10 --cacert "$tmp/ca-first.crt" \
  --resolve new.sites.test:18443:127.0.0.1 -w ' %{local_port}' https://new.sites.test:18443/) \
  || { cat "$tmp/caddy.log"; fail "a new site host did not get the wildcard certificate"; }
[ "${got% *}" = "127.0.0.1:${got#* }" ] || fail "the wildcard block does not pass the real address: '$got'"
[ -s "$tmp/asked.log" ] && fail "Caddy asked Dalan about a host the wildcard certificate covers: $(cat "$tmp/asked.log")"
grep -qi 'obtaining certificate' "$tmp/caddy.log" && fail "Caddy went to a certificate authority: $(grep -i 'obtaining' "$tmp/caddy.log")"
echo "PASS OPS-18 a new site host gets the wildcard certificate; Caddy asks no one"

# A renewal: the same site block, a new certificate file. Requests run all the time.
probe & prober=$!
sleep 1
new_cert second
hook
sleep 1
touch "$tmp/stop"; wait "$prober"
kill -0 "$proxy" 2>/dev/null || fail "Caddy stopped during the reload"
[ "$(served)" = second ] || { cat "$tmp/caddy.log"; fail "after the renewal Caddy still serves the old certificate"; }
[ -s "$tmp/failed.log" ] && fail "$(wc -l < "$tmp/failed.log") requests failed twice during the reload: $(sort "$tmp/failed.log" | uniq -c | tr '\n' ' ')"
[ "$(wc -l < "$tmp/ok.log")" -ge 10 ] || fail "too few requests ran during the reload to tell"
curl -s --noproxy "*" --max-time 3 http://127.0.0.1:2019/config/ >/dev/null && fail "the admin API listens on a TCP port"
echo "PASS OPS-18 reload without downtime: the same Caddy serves the new certificate, no request failed, admin only on a socket"

# Rule: OPS-22 a request during a restart waits for Dalan, not 502
# Like a deploy: Dalan stops, a visitor posts, Dalan is back 2 s later.
kill "$upstream"; wait "$upstream" 2>/dev/null || true
sleep 1.5 # Caddy asks /ready every second, so it knows Dalan is down
: > "$tmp/served.log"
curl -s -o /dev/null -w '%{http_code} %{time_total}\n' --max-time 30 -X POST -d 'hello' http://127.0.0.1:18080/api/send > "$tmp/code" & waiter=$!
sleep 2
start_upstream
wait "$waiter" || true
read -r code took < "$tmp/code"
[ "$code" = 200 ] || { cat "$tmp/caddy.log"; fail "a POST during a restart got $code, want 200 after the wait"; }
awk -v t="$took" 'BEGIN { exit !(t >= 2) }' || fail "the POST came back in ${took}s, before Dalan was back"
grep -qx 'POST /api/send' "$tmp/served.log" || fail "Dalan did not get the waiting POST: $(cat "$tmp/served.log")"
echo "PASS OPS-22 a POST during a restart waits and gets 200 when Dalan is back"

# Rule: OPS-22 no traffic while /ready says 503
touch "$tmp/notready"
sleep 1.5
: > "$tmp/served.log"
curl -s -o /dev/null -w '%{http_code}' --max-time 30 http://127.0.0.1:18080/page > "$tmp/code" & waiter=$!
sleep 2
[ -s "$tmp/served.log" ] && fail "Dalan got traffic while /ready said 503: $(cat "$tmp/served.log")"
rm "$tmp/notready"
wait "$waiter" || true
[ "$(cat "$tmp/code")" = 200 ] || fail "the request held for /ready got $(cat "$tmp/code"), want 200"
grep -qx 'GET /page' "$tmp/served.log" || fail "Dalan did not get the held request"
# The wait must be longer than a normal stop (OPS-03).
wait_s=$(sed -n 's/.*lb_try_duration {\$DALAN_UPSTREAM_WAIT:\([0-9]*\)s}.*/\1/p' "$root/deploy/Caddyfile")
shutdown_s=$(grep -o '"ShutdownTimeoutSeconds": *[0-9]*' "$root/src/Dalan.Host/appsettings.json" | grep -o '[0-9]*$')
[ -n "$wait_s" ] && [ "$wait_s" -gt "$shutdown_s" ] || fail "DALAN_UPSTREAM_WAIT (${wait_s:-none}s) is not more than ShutdownTimeoutSeconds ($shutdown_s)"
echo "PASS OPS-22 no traffic until /ready says 200; the wait is longer than a normal stop"
