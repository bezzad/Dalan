#!/usr/bin/env bash
# Prepare a fresh Ubuntu server for the first deploy (OPS-09, OPS-10, OPS-13, OPS-14). Run as root, on the server.
# Safe to run again: it never changes a line of an existing /etc/dalan/dalan.env (it may add the mail lines).
# deploy/install.sh copies this folder and the Caddy binary to the server and runs it.
#
# Usage: setup.sh <site domain> <api domain> <deploy public key file>
# Optional settings.env next to this script (install.sh writes it): ADMIN_PHONES, SMS (log or smsir), SMSIR_KEY,
#   ROTATE_SECRETS=1, GITHUB_CLIENT_ID and GITHUB_CLIENT_SECRET, GOOGLE_CLIENT_ID and GOOGLE_CLIENT_SECRET. They are written into dalan.env, each run. SMS=log sends login codes only to ADMIN_PHONES, into the log.
#   SITES_DOMAIN (the users' sites, for example dalancloud.ir, and the demo links on the domain itself; empty: both are off)
#   and TUNNEL_DOMAIN (default tunnel.<site domain>)
#   go into domains.env, each run (OPS-15).
#   PULL_DEPLOY=1: the server builds and deploys main itself (OPS-16): the .NET SDK and Node folders that install.sh
#   copies (dotnet/, node/) go to /opt/dalan/tools, the deploy user gets a GitHub key, and dalan-pull.timer starts.
#   ROTATE_SECRETS=1 makes new secrets (database password, signing key, push keys) in an existing dalan.env.
#   ARVAN_API_KEY (needs SITES_DOMAIN) and CERT_EMAIL (optional): one wildcard certificate for the sites (OPS-18). The key
#   goes into /etc/dalan/arvan.env (root only), lego (copied by install.sh) to /usr/local/bin, and dalan-cert.timer starts.
#   Without the key nothing changes; a server that has arvan.env keeps it and its timer.
# Settings (environment):
#   SWAP_MB      default 2048. A server with no swap gets a swap file of this size (0: none).
#   DALAN_ROOT   for tests only (default empty, the real /); MEMINFO for tests only (default /proc/meminfo)
set -euo pipefail

site="${1:?site domain is required, for example dalanet.ir}"
api="${2:?api domain is required, for example api.dalanet.ir}"
key_file="${3:?public key file of the CI deploy user is required}"
here="$(cd "$(dirname "$0")" && pwd)"
root="${DALAN_ROOT:-}"

[ ! -f "$here/settings.env" ] || . "$here/settings.env"
# OPS-16: the server builds main itself; git and the agent's Native AOT build need these.
build_packages=""; [ "${PULL_DEPLOY:-}" != 1 ] || build_packages="git clang zlib1g-dev"

echo "Packages (from the Ubuntu mirror)"
apt-get update -q
# .NET needs ICU; its package name has the version in it (libicu74 on 24.04), so ask apt for the one this Ubuntu has.
icu=$(apt-cache search --names-only '^libicu[0-9]+$' | awk '{ print $1 }' | sort -V | tail -n 1)
# Postfix asks questions while it installs; these are the answers.
printf 'postfix postfix/main_mailer_type select Internet Site\npostfix postfix/mailname string %s\n' "$site" | debconf-set-selections
DEBIAN_FRONTEND=noninteractive apt-get install -y -q postgresql curl rsync nftables openssl librsvg2-bin librsvg2-2 $icu postfix opendkim opendkim-tools $build_packages

swap_mb="${SWAP_MB:-2048}"
memory_mb=$(awk '/^MemTotal:/ { print int($2 / 1024) }' "${MEMINFO:-/proc/meminfo}")
if [ "$swap_mb" -gt 0 ] && [ -z "$(swapon --show --noheadings)" ] && [ ! -f "$root/swapfile" ]; then
  echo "Swap file of $swap_mb MB (the server has $memory_mb MB of memory)"
  fallocate -l "${swap_mb}M" "$root/swapfile"
  chmod 600 "$root/swapfile"
  mkswap "$root/swapfile" >/dev/null
  swapon "$root/swapfile"
  echo '/swapfile none swap sw 0 0' >> "$root/etc/fstab"
fi

echo "Users"
id dalan >/dev/null 2>&1 || useradd --system --home-dir /var/lib/dalan --shell /usr/sbin/nologin dalan
# OPS-18: Caddy reads the wildcard certificate's key by this group; caddy.service names it, so it is made always.
getent group dalan-cert >/dev/null || groupadd --system dalan-cert
id deploy >/dev/null 2>&1 || useradd --create-home --shell /bin/bash deploy
install -d -m 700 -o deploy -g deploy "$root/home/deploy/.ssh"
install -m 600 -o deploy -g deploy "$key_file" "$root/home/deploy/.ssh/authorized_keys"
# deploy.sh needs only this one command with root rights. Not "install /dev/stdin": install on Ubuntu 26.04 cannot read it.
sudoers="$root/etc/sudoers.d/dalan-deploy"
rm -f "$sudoers"
echo 'deploy ALL=(root) NOPASSWD: /usr/bin/systemctl restart dalan' > "$sudoers"
chmod 440 "$sudoers"

echo "Folders"
install -d -m 755 -o deploy -g deploy "$root/opt/dalan" "$root/opt/dalan/releases"
install -d -m 750 -o root -g dalan "$root/etc/dalan"
# OPS-20: root writes the archives; the server reads them and writes only uploads and requests (docs/SERVER.md section 4).
install -d -m 750 -o root -g dalan "$root/var/backups/dalan"
install -d -m 700 -o dalan -g dalan "$root/var/backups/dalan/uploads" "$root/var/backups/dalan/requests"

base64url() { base64 -w0 | tr '+/' '-_' | tr -d '='; }
hex_bytes() { local hex; hex=$(cat); printf '%b' "$(printf '%s' "$hex" | sed 's/../\\x&/g')"; }
sql() { sudo -u postgres psql -Atq -c "$1"; }

env_file="$root/etc/dalan/dalan.env"
domains_file="$root/etc/dalan/domains.env"
# OPS-20 (m69): dalan.service too, so a new unit (a new folder it may write, a new setting) takes effect in this run.
settings_hash() { { cat "$env_file" "$domains_file" "$root/etc/systemd/system/dalan.service" 2>/dev/null || true; } | sha256sum; }
settings_before=$(settings_hash)
# Replace the line "$1=..." in dalan.env (or add it); with no $2, only remove it. Keeps the file's owner and mode.
set_env() {
  local lines
  lines=$(grep -v "^$1=" "$env_file" || true)
  { printf '%s\n' "$lines"; [ $# -lt 2 ] || printf '%s=%s\n' "$1" "$2"; } > "$env_file"
}

if [ ! -f "$env_file" ]; then
  echo "New $env_file"
  (umask 027 && cat > "$env_file" <<'ENV'
# Dalan server secrets. Made by deploy/setup.sh; never commit this file.
# After a change by hand: sudo systemctl restart dalan
# SMS and admin phones: install.sh sets them (ADMIN_PHONES, SMS, SMSIR_KEY), or by hand:
# Notification__SmsProvider=smsir
# Notification__SmsIr__ApiKey=
# Identity__AdminPhones=
ENV
  )
  ROTATE_SECRETS=1
fi
if ! grep -q '^Notification__Smtp__Host=' "$env_file"; then
  echo "Email lines (added to $env_file)"
  cat >> "$env_file" <<ENV
# Login emails go through the Postfix of this server (made by deploy/setup.sh).
Notification__EmailProvider=smtp
Notification__Smtp__Host=127.0.0.1
Notification__Smtp__Port=25
Notification__Smtp__StartTls=false
Notification__Smtp__From=Dalan <no-reply@$site>
ENV
fi
chown root:dalan "$env_file"
chmod 640 "$env_file"

if [ "${ROTATE_SECRETS:-}" = 1 ]; then
  # New secrets: database password, signing key (everyone logs in again), push keys (browsers subscribe again).
  echo "Secrets (new)"
  password=$(openssl rand -hex 24)
  # .NET reads the signing key as PKCS#8; genpkey alone writes SEC1 in DER.
  signing_key=$(openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 | openssl pkcs8 -topk8 -nocrypt -outform DER | base64 -w0)
  # A P-256 private key in DER (SEC1): the 32 private bytes start at byte 7, the last 65 bytes are the public key.
  der=$(openssl ecparam -name prime256v1 -genkey -noout -outform DER | od -An -tx1 -v | tr -d ' \n')
  if [ -z "$(sql "SELECT 1 FROM pg_roles WHERE rolname = 'dalan'")" ]; then
    sql "CREATE ROLE dalan LOGIN PASSWORD '$password'"
  else
    sql "ALTER ROLE dalan LOGIN PASSWORD '$password'"
  fi
  set_env ConnectionStrings__Dalan "Host=localhost;Database=dalan;Username=dalan;Password=$password"
  set_env Identity__SigningKey "$signing_key"
  set_env Notification__Push__PublicKey "$(printf '%s' "${der: -130}" | hex_bytes | base64url)"
  set_env Notification__Push__PrivateKey "$(printf '%s' "${der:14:64}" | hex_bytes | base64url)"
fi
# AUTH-42, AUTH-43: the key of "Login with Dalan" signs the sites' ID tokens, and each site's user ids are made from it.
# Made once, also on an older server, and never with ROTATE_SECRETS: a new one would give every site's users new ids.
# A server that ran a release before this setup made the key itself in its state folder: keep that one.
oauth_file="$root/var/lib/dalan/oauth-signing-key"
if ! grep -q '^Identity__OAuthSigningKey=.' "$env_file"; then
  if [ -s "$oauth_file" ]; then
    echo "Login with Dalan key (kept from $oauth_file)"
    set_env Identity__OAuthSigningKey "$(tr -d ' \n' < "$oauth_file")"
  else
    echo "Login with Dalan key (new)"
    set_env Identity__OAuthSigningKey "$(openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 | openssl pkcs8 -topk8 -nocrypt -outform DER | base64 -w0)"
  fi
fi

[ -z "${ADMIN_PHONES:-}" ] || set_env Identity__AdminPhones "$ADMIN_PHONES"
[ -z "${SMSIR_KEY:-}" ] || set_env Notification__SmsIr__ApiKey "$SMSIR_KEY"
case "${SMS:-}" in
  "") ;;
  log) set_env Notification__SmsProvider log
       set_env Notification__LogSmsPhones "${ADMIN_PHONES:?SMS=log needs ADMIN_PHONES}" ;;
  smsir) set_env Notification__SmsProvider smsir
         set_env Notification__LogSmsPhones ;;
  *) echo "SMS must be log or smsir, not '$SMS'" >&2; exit 2 ;;
esac
# OPS-14: "Log in with GitHub". The callback address must be the one in the GitHub OAuth app.
if [ -n "${GITHUB_CLIENT_ID:-}" ] && [ -n "${GITHUB_CLIENT_SECRET:-}" ]; then
  set_env Identity__GitHub__ClientId "$GITHUB_CLIENT_ID"
  set_env Identity__GitHub__ClientSecret "$GITHUB_CLIENT_SECRET"
  set_env Identity__GitHub__CallbackUrl "https://$site/api/auth/github/callback"
fi
# AUTH-54: "Log in with Google". The callback address must be an authorized redirect URI of the Google OAuth client.
if [ -n "${GOOGLE_CLIENT_ID:-}" ] && [ -n "${GOOGLE_CLIENT_SECRET:-}" ]; then
  set_env Identity__Google__ClientId "$GOOGLE_CLIENT_ID"
  set_env Identity__Google__ClientSecret "$GOOGLE_CLIENT_SECRET"
  set_env Identity__Google__CallbackUrl "https://$site/api/auth/google/callback"
fi

echo "Database"
if [ -z "$(sql "SELECT 1 FROM pg_database WHERE datname = 'dalan'")" ]; then
  sql "CREATE DATABASE dalan OWNER dalan"
fi

echo "Mail (send only, signed with DKIM)"
# Only Dalan on this server may send; nothing listens outside. IPv4 only: the address has a reverse DNS name.
postconf -e "myhostname = $site" "myorigin = $site" "mydestination = localhost" "inet_interfaces = loopback-only" \
  "inet_protocols = ipv4" "smtp_tls_security_level = may" "smtpd_milters = inet:127.0.0.1:8891" \
  'non_smtpd_milters = $smtpd_milters' "milter_default_action = accept"
dkim_key="$root/etc/dkimkeys/dalan.private"
if [ ! -f "$dkim_key" ]; then
  install -d -m 700 -o opendkim -g opendkim "$root/etc/dkimkeys"
  opendkim-genkey -b 2048 -D "$root/etc/dkimkeys" -d "$site" -s dalan
  chown opendkim:opendkim "$dkim_key"
fi
cat > "$root/etc/opendkim.conf" <<CONF
# Made by deploy/setup.sh.
Syslog yes
UMask 007
UserID opendkim
PidFile /run/opendkim/opendkim.pid
Mode s
Domain $site
Selector dalan
KeyFile /etc/dkimkeys/dalan.private
Socket inet:8891@127.0.0.1
Canonicalization relaxed/simple
OversignHeaders From
CONF
systemctl enable opendkim.service postfix.service
systemctl restart opendkim.service postfix.service

echo "Caddy and units"
install -d -m 755 "$root/opt/dalan/tools"
# install.sh sends Caddy (and Node and the .NET SDK) only when this server has another version; <tool>.version says which.
if [ -f "$here/caddy" ]; then
  install -m 755 "$here/caddy" "$root/usr/local/bin/caddy"
  install -m 644 "$here/caddy.version" "$root/opt/dalan/tools/caddy.version"
fi
install -d -m 755 "$root/etc/caddy"
install -m 644 "$here/Caddyfile" "$root/etc/caddy/Caddyfile"
# Domains for Caddy and for the links the server makes; written each run, so a new domain needs only a new run.
tunnel="${TUNNEL_DOMAIN:-tunnel.$site}"
printf 'DALAN_SITE_DOMAIN=%s\nDALAN_API_DOMAIN=%s\nDALAN_TUNNEL_DOMAIN=%s\nAdmin__SiteUrl=https://%s\nAdmin__BotApiUrl=https://%s\nNotification__Push__Subject=https://%s\nSites__TunnelUrl=https://%s\nSites__Domain=%s\nSites__DemoHost=%s\n' \
  "$site" "$api" "$tunnel" "$site" "$api" "$site" "$tunnel" "${SITES_DOMAIN:-}" "${SITES_DOMAIN:-}" > "$domains_file"
chmod 644 "$domains_file"
rm -f "$root/etc/dalan/caddy.env"
install -m 755 "$here/backup.sh" "$here/restore.sh" "$here/prune.sh" "$here/drill.sh" "$here/units.sh" "$root/opt/dalan/tools/"
# OPS-30: no dependency from dalan.service. A machine without the converter can still serve chats.
icon_socket_changed=false
cmp -s "$here/dalan-icon.socket" "$root/etc/systemd/system/dalan-icon.socket" || icon_socket_changed=true
for unit in dalan.service dalan-icon.socket dalan-icon@.service caddy.service dalan-backup.service dalan-backup.timer dalan-backup.path dalan-restore.path dalan-restore.service dalan-prune.path dalan-prune.service dalan-units.path dalan-units.service; do
  install -m 644 "$here/$unit" "$root/etc/systemd/system/$unit"
done
systemctl daemon-reload
systemctl enable dalan.service
if $icon_socket_changed; then systemctl try-restart dalan-icon.socket; fi
systemctl enable --now dalan-icon.socket
systemctl enable --now dalan-backup.timer dalan-backup.path dalan-restore.path dalan-prune.path
# OPS-27: each deploy brings its own units and root tools.
systemctl enable --now dalan-units.path

if [ "${PULL_DEPLOY:-}" = 1 ]; then
  echo "Build on this server (OPS-16)"
  for tool in dotnet node; do
    [ -d "$here/$tool" ] || continue
    rm -rf "$root/opt/dalan/tools/$tool"
    cp -a "$here/$tool" "$root/opt/dalan/tools/$tool"
    install -m 644 "$here/$tool.version" "$root/opt/dalan/tools/$tool.version"
  done
  install -m 755 "$here/pull-deploy.sh" "$root/opt/dalan/tools/"
  for unit in dalan-pull.service dalan-pull.timer; do
    install -m 644 "$here/$unit" "$root/etc/systemd/system/$unit"
  done
  # A read-only key for the repository; port 443, because port 22 to GitHub is often closed from Iran.
  github_key="$root/home/deploy/.ssh/github"
  [ -f "$github_key" ] || ssh-keygen -q -t ed25519 -N '' -C "dalan-pull@$site" -f "$github_key"
  printf 'Host github.com\n  HostName ssh.github.com\n  Port 443\n  User git\n  IdentityFile ~/.ssh/github\n  IdentitiesOnly yes\n  StrictHostKeyChecking yes\n' \
    > "$root/home/deploy/.ssh/config"
  # GitHub's published host keys for port 443 (docs.github.com, "GitHub's SSH key fingerprints"); never trust on first use.
  # If GitHub changes a key, update these lines and run install.sh again.
  cat > "$root/home/deploy/.ssh/known_hosts" <<'KEYS'
[ssh.github.com]:443 ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJl
[ssh.github.com]:443 ecdsa-sha2-nistp256 AAAAE2VjZHNhLXNoYTItbmlzdHAyNTYAAAAIbmlzdHAyNTYAAABBBEmKSENjQEezOmxkZMy7opKgwFB9nkt5YRrYMjNuG5N87uRgg6CLrbo5wAdT/y6v0mKV0U2w0WZ2YB/++Tpockg=
[ssh.github.com]:443 ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAABgQCj7ndNxQowgcQnjshcLrqPEiiphnt+VTTvDP6mHBL9j1aNUkY4Ue1gvwnGLVlOhGeYrnZaMgRK6+PKCUXaDbC7qtbW8gIkhL7aGCsOr/C56SJMy/BCZfxd1nWzAOxSDPgVsmerOBYfNqltV9/hWCqBywINIR+5dIg6JTJ72pcEpEjcYgXkE2YEFXV1JHnsKgbLWNlhScqb2UmyRkQyytRLtL+38TGxkxCflmO+5Z8CSSNY7GidjMIZ7Q4zMjA2n1nGrlTDkzwDCsw+wqFPGQA179cnfGWOWRVruj16z6XyvxvjJwbz0wQZ75XK5tKSb7FNyeIEs4TT4jk+S4dhPeAUC5y+bDYirYgM4GC7uEnztnZyaVWQ7B381AK4Qdrwt51ZqExKbQpTUNn+EjqoTwvqNj4kqx5QUCI0ThS/YkOxJCXmPUWZbhjpCg56i+2aB6CmK2JGhn57K5mj0MNdBXA4/WnwH6XoPWJzK5Nyu2zB3nAZp+S5hpQs+p1vN1/wsjk=
KEYS
  chown deploy:deploy "$github_key" "$github_key.pub" "$root/home/deploy/.ssh/config" "$root/home/deploy/.ssh/known_hosts"
  systemctl daemon-reload
  systemctl enable --now dalan-pull.timer
  pull_key=$(cat "$github_key.pub")
fi

# OPS-18: one wildcard certificate for the sites, by a DNS challenge at ArvanCloud.
arvan_file="$root/etc/dalan/arvan.env"
if [ -n "${ARVAN_API_KEY:-}" ] || [ -f "$arvan_file" ]; then
  echo "Wildcard certificate of the sites (OPS-18)"
  if [ -n "${ARVAN_API_KEY:-}" ]; then
    [ -n "${SITES_DOMAIN:-}" ] || { echo "ARVAN_API_KEY needs SITES_DOMAIN" >&2; exit 2; }
    # Only root reads it; only dalan-cert.service uses it.
    (umask 077 && printf 'ARVANCLOUD_API_KEY="%s"\nCERT_EMAIL="%s"\n' "$ARVAN_API_KEY" "${CERT_EMAIL:-}" > "$arvan_file")
  fi
  chown root:root "$arvan_file"
  chmod 600 "$arvan_file"
  if [ -f "$here/lego" ]; then
    install -m 755 "$here/lego" "$root/usr/local/bin/lego"
    install -m 644 "$here/lego.version" "$root/opt/dalan/tools/lego.version"
  fi
  install -m 755 "$here/wildcard-cert.sh" "$root/opt/dalan/tools/"
  for unit in dalan-cert.service dalan-cert.timer; do
    install -m 644 "$here/$unit" "$root/etc/systemd/system/$unit"
  done
  systemctl daemon-reload
  systemctl enable --now dalan-cert.timer
  cert_now=1
fi
systemctl enable caddy.service
systemctl restart caddy.service
# The first certificate now, not at the next timer run (lego does nothing when none is due).
[ -z "${cert_now:-}" ] || systemctl start --no-block dalan-cert.service
# A running Dalan reads new settings, domains, email lines or a new dalan.service only after a restart.
[ "$(settings_hash)" = "$settings_before" ] || systemctl try-restart dalan.service

# The key file has the record in quoted pieces; DNS panels want one line.
dkim_record=$(tr -d '\n' < "$root/etc/dkimkeys/dalan.txt" | grep -o '"[^"]*"' | tr -d '"\t\n ' | sed 's/;/; /g; s/ $//')
cat <<DNS

DNS records (A, to this server): $site, $api, $tunnel${SITES_DOMAIN:+, $SITES_DOMAIN, *.$SITES_DOMAIN}

DNS records for $site (TXT):
  $site                      v=spf1 a -all
  dalan._domainkey.$site     $dkim_record
  _dmarc.$site               v=DMARC1; p=none
Reverse DNS: not needed; only if a mail provider rejects us, set it to $site (provider panel)

DNS
[ -z "${pull_key:-}" ] || printf '\nGitHub, repository Settings, Deploy keys, Add (read only), so this server can take main:\n  %s\n' "$pull_key"
echo "Done. Next: the first deploy (docs/SERVER.md section 3), and see docs/SERVER.md for the SMS settings."
