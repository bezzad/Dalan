#!/usr/bin/env bash
# OPS-21: SSH for the server-setup workflow, on a GitHub runner. Never on the server.
# Usage: SSH_KEY=<private key> KNOWN_HOSTS=<ssh-keyscan output> deploy/ci-ssh.sh <user@server>
# Writes the key and the pinned host keys to ~/.ssh (never trusts on first use), then checks the server answers.
set -euo pipefail

target="${1:?user@server is required}"
host="${target#*@}"
fail() { echo "::error title=Server setup::$*" >&2; exit 1; }

[ -n "${SSH_KEY:-}" ] || fail "The secret SERVER_ROOT_SSH_KEY is empty: add the private key that logs in as $target (GitHub, Settings, Secrets and variables, Actions)."
[ -n "${KNOWN_HOSTS:-}" ] || fail "The secret DEPLOY_KNOWN_HOSTS is empty: add the output of 'ssh-keyscan $host'."
grep -qF "$host" <<< "$KNOWN_HOSTS" || fail "DEPLOY_KNOWN_HOSTS has no key for $host: add the output of 'ssh-keyscan $host'."

dir="${SSH_DIR:-$HOME/.ssh}"
install -m 700 -d "$dir"
(umask 077 && printf '%s\n' "$SSH_KEY" | tr -d '\r' > "$dir/dalan-server" && printf '%s\n' "$KNOWN_HOSTS" > "$dir/known_hosts")
# BatchMode: no password prompt; the keepalives notice a link that stalls (Iran's links do).
cat > "$dir/config" <<CONFIG
Host $host
  IdentityFile $dir/dalan-server
  IdentitiesOnly yes
  UserKnownHostsFile $dir/known_hosts
  StrictHostKeyChecking yes
  BatchMode yes
  ConnectTimeout 30
  ServerAliveInterval 15
  ServerAliveCountMax 8
CONFIG
chmod 600 "$dir/config"

# Three tries: a link from abroad to Iran often stalls once.
for try in 1 2 3; do
  if out=$(ssh -F "$dir/config" "$target" true 2>&1); then echo "The server answers."; exit 0; fi
  echo "Try $try: $out" >&2
  [ "$try" = 3 ] || sleep "$((try * ${SSH_RETRY_SECONDS:-10}))"
done
case "$out" in
  *"Host key verification failed"*|*"REMOTE HOST IDENTIFICATION"*)
    fail "The server's host key is not the one in DEPLOY_KNOWN_HOSTS. If the server was reinstalled, put the new output of 'ssh-keyscan $host' there." ;;
  *"Permission denied"*)
    fail "The server refused the key in SERVER_ROOT_SSH_KEY: its public key must be in /root/.ssh/authorized_keys on $host." ;;
  *)
    fail "GitHub cannot reach $host over SSH (port 22): the server or Iran's border may block foreign addresses. Run install.sh from your own computer instead (docs/SERVER.md section 2)." ;;
esac
