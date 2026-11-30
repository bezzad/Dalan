#!/usr/bin/env bash
# Rule: OPS-21
# The server-setup workflow and deploy/ci-ssh.sh with a fake ssh and a fake home folder.
set -euo pipefail
repo="$(cd "$(dirname "$0")/../.." && pwd)"
script="$repo/deploy/ci-ssh.sh"
workflow="$repo/.github/workflows/server-setup.yml"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
mkdir "$tmp/bin"

# The workflow: after a merge that changes the setup, and by hand; one at a time with the deploy; the secret names.
for line in 'branches: [main]' '- deploy/**' 'workflow_dispatch:' 'group: deploy-production' 'cancel-in-progress: false' \
            'secrets.SERVER_ROOT_SSH_KEY' 'secrets.DEPLOY_KNOWN_HOSTS' 'secrets.DEPLOY_HOST' 'root@${DEPLOY_HOST#*@}' 'secrets.ARVAN_API_KEY' 'bash deploy/ci-ssh.sh' \
            'bash deploy/install.sh "$SERVER_HOST" "$SITE_DOMAIN" "$API_DOMAIN"' "SITES_DOMAIN: \${{ vars.SITES_DOMAIN || 'dalans.ir' }}"; do
  grep -qF -- "$line" "$workflow" || fail "the workflow has no: $line"
done
grep -qE '[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+' "$workflow" && fail "the server address must come from the secret DEPLOY_HOST"
grep -q 'continue-on-error' "$workflow" && fail "a step may not ignore its failure"
grep -q 'StrictHostKeyChecking no\|ssh-keyscan "' "$workflow" "$script" && fail "the host key must be pinned, never trusted on first use"
echo "PASS OPS-21 the workflow runs install.sh after a setup change on main and by hand, with the pinned host key, on the server in DEPLOY_HOST"

# Rule: OPS-26 the Google client comes from two optional secrets, into install.sh's environment (never a command line)
for line in 'GOOGLE_CLIENT_ID: ${{ secrets.GOOGLE_CLIENT_ID }}' 'GOOGLE_CLIENT_SECRET: ${{ secrets.GOOGLE_CLIENT_SECRET }}'; do
  grep -qF -- "$line" "$workflow" || fail "the workflow has no: $line"
done
echo "PASS OPS-26 the workflow passes the Google client secrets to install.sh"

# The fake ssh: prints $tmp/ssh.out and exits with $tmp/ssh.code.
printf '#!/bin/sh\necho "ssh $*" >> %s/ssh.log\ncat %s/ssh.out 2>/dev/null\nexit $(cat %s/ssh.code)\n' "$tmp" "$tmp" "$tmp" > "$tmp/bin/ssh"
chmod +x "$tmp/bin/ssh"
run() { PATH="$tmp/bin:$PATH" SSH_DIR="$tmp/ssh" SSH_RETRY_SECONDS=0 bash "$script" root@203.0.113.10 > "$tmp/out" 2>&1; }
export SSH_KEY=$'-----BEGIN OPENSSH PRIVATE KEY-----\r\nabc\r\n-----END OPENSSH PRIVATE KEY-----' KNOWN_HOSTS='203.0.113.10 ssh-ed25519 AAAA'

echo 0 > "$tmp/ssh.code"
run || fail "a server that answers failed: $(cat "$tmp/out")"
[ "$(stat -c %a "$tmp/ssh/dalan-server")" = 600 ] || fail "the key file may be read by others"
grep -q $'\r' "$tmp/ssh/dalan-server" && fail "the key keeps Windows line ends"
grep -qx '  StrictHostKeyChecking yes' "$tmp/ssh/config" || fail "no strict host key check"
grep -qx '203.0.113.10 ssh-ed25519 AAAA' "$tmp/ssh/known_hosts" || fail "the host key was not written"
echo "PASS OPS-21 the key and the pinned host key are written, and the server is checked"

SSH_KEY= run && fail "an empty key passed"
grep -q 'SERVER_ROOT_SSH_KEY is empty' "$tmp/out" || fail "no clear message for an empty key: $(cat "$tmp/out")"
KNOWN_HOSTS='198.51.100.1 ssh-ed25519 AAAA' run && fail "host keys of another server passed"
grep -q 'DEPLOY_KNOWN_HOSTS has no key for 203.0.113.10' "$tmp/out" || fail "no clear message for other host keys: $(cat "$tmp/out")"

echo 255 > "$tmp/ssh.code"
rm -f "$tmp/ssh.log"
echo 'ssh: connect to host 203.0.113.10 port 22: Connection timed out' > "$tmp/ssh.out"
run && fail "a server that does not answer passed"
[ "$(wc -l < "$tmp/ssh.log")" = 3 ] || fail "not three tries"
grep -q 'GitHub cannot reach 203.0.113.10' "$tmp/out" || fail "no clear message when GitHub cannot reach the server: $(cat "$tmp/out")"
echo 'root@203.0.113.10: Permission denied (publickey).' > "$tmp/ssh.out"
run && fail "a refused key passed"
grep -q '/root/.ssh/authorized_keys' "$tmp/out" || fail "no clear message for a refused key: $(cat "$tmp/out")"
echo 'Host key verification failed.' > "$tmp/ssh.out"
run && fail "a wrong host key passed"
grep -q 'not the one in DEPLOY_KNOWN_HOSTS' "$tmp/out" || fail "no clear message for a wrong host key: $(cat "$tmp/out")"
echo "PASS OPS-21 a server GitHub cannot reach, a refused key or a wrong host key each fail with what to do"
