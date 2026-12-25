#!/usr/bin/env bash
# OPS-24: moves Dalan from the old server to a new one. Runs on a GitHub runner (workflow server-move), never on a server.
# Usage: deploy/move.sh prepare|cutover|install|dns|finish|status root@<old> root@<new> <site domain> <api domain>
#   prepare  install.sh on the new server with the old server's deploy key and GitHub key (GitHub knows that one, so no
#            new deploy key), then the new server's first build of main. The old server keeps running.
#   cutover  the signed agent files go to the new server (DEL-25); the old server stops (its build and Dalan) and makes a
#            last backup; it is restored on the new server and install.sh runs again there. With ARVAN_API_KEY, every A
#            record of the site domain and SITES_DOMAIN at ArvanCloud that holds the old address then gets the new one, and
#            finish runs. If a step fails, Dalan on the old server starts again.
#   install  without the old server (the owner restores his own backup): install.sh on the new server with the deploy key
#            in DEPLOY_PUB, then its first build starts. Prints the new GitHub key for the owner to add.
#   dns      without the old server: the A records that hold the old address move to the new one, then finish.
#   status   the new server only: its release, /health and the end of its build log.
#   finish   checks the site and API domains point to the new server, restarts Caddy there so it asks for the
#            certificates at once, and checks https://<site>/ answers (/health is 404 from outside, OPS-06). Run it alone after moving DNS records by hand.
# Settings: as install.sh (SITES_DOMAIN, ARVAN_API_KEY, PULL_DEPLOY); BUILD_WAIT_SECONDS (default 2400),
#   POLL_SECONDS (default 30), ARVAN_API (default https://napi.arvancloud.ir/cdn/4.0); INSTALL_SH for tests only.
set -euo pipefail
step="${1:?prepare, cutover or finish}"; old="${2:?root@<old server>}"; new="${3:?root@<new server>}"
site="${4:?site domain}"; api="${5:?api domain}"
here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
old_stopped=
cleanup() {
  local code=$?
  if [ "$code" != 0 ] && [ -n "$old_stopped" ]; then
    echo "The move failed: Dalan on the old server starts again." >&2
    ssh "$old" 'systemctl start dalan.service; systemctl enable --now dalan-pull.timer' || echo "::error::Could not start Dalan on $old again" >&2
  fi
  rm -rf "$work"
}
trap cleanup EXIT
fail() { echo "::error title=Server move::$*" >&2; exit 1; }
poll="${POLL_SECONDS:-30}"

# setup.sh writes the deploy user's key each run: the new server gets the key the old one has, or DEPLOY_PUB.
deploy_key() {
  if [ -n "${DEPLOY_PUB:-}" ]; then printf '%s\n' "$DEPLOY_PUB" > "$work/deploy.pub"
  else ssh "$old" 'cat /home/deploy/.ssh/authorized_keys' > "$work/deploy.pub"; fi
  [ -s "$work/deploy.pub" ] || fail "No deploy key: /home/deploy/.ssh/authorized_keys on $old is empty"
}
arvan="${ARVAN_API:-https://napi.arvancloud.ir/cdn/4.0}"
zones() { echo "$site"; [ -z "${SITES_DOMAIN:-}" ] || echo "$SITES_DOMAIN"; }
# The A records of a zone at ArvanCloud that hold an address: "<id> <record JSON>" per line.
records_with() {
  curl -fsS -H "Authorization: $ARVAN_API_KEY" "$arvan/domains/$1/dns-records?page=1&per_page=300" \
    | jq -c --arg ip "$2" '.data[] | select((.type | ascii_downcase) == "a" and any(.value[]?; .ip == $ip)) | [.id, .] '
}
dns_check() {
  local found
  found=$(records_with "$site" "${old#*@}") || fail "ArvanCloud does not list the DNS records of $site: give ARVAN_API_KEY DNS access to it"
  [ -n "$found" ] || fail "No A record of $site at ArvanCloud holds ${old#*@}"
}
dns_switch() {
  local zone line id body
  for zone in $(zones); do
    records_with "$zone" "${old#*@}" > "$work/records" || fail "ArvanCloud does not list the DNS records of $zone"
    while read -r line; do
      id=$(jq -r '.[0]' <<< "$line")
      body=$(jq -c --arg old "${old#*@}" --arg new "${new#*@}" '.[1] | {type, name, ttl, cloud: false,
        upstream_https: (.upstream_https // "default"),
        ip_filter_mode: (.ip_filter_mode // {count: "single", order: "none", geo_filter: "none"}),
        value: [.value[] | if .ip == $old then .ip = $new else . end]}' <<< "$line")
      echo "DNS $zone $(jq -r .name <<< "$body") -> ${new#*@}"
      curl -fsS -X PUT -H "Authorization: $ARVAN_API_KEY" -H 'Content-Type: application/json' -d "$body" \
        "$arvan/domains/$zone/dns-records/$id" > /dev/null || fail "ArvanCloud did not change the record $id of $zone"
    done < "$work/records"
  done
}
finish() {
  local address="${new#*@}" name got tries
  for name in "$site" "$api"; do
    tries=0
    until got=$(ssh "$new" "getent ahostsv4 $name | awk 'NR==1 { print \$1 }'") && [ "$got" = "$address" ]; do
      tries=$((tries + 1))
      [ "$tries" -lt "${DNS_TRIES:-12}" ] || fail "$name points to '$got', not $address: change its A record at ArvanCloud and wait a few minutes"
      sleep "$poll"
    done
  done
  ssh "$new" 'systemctl restart caddy.service'
  tries=0
  # The front page: /health is 404 from outside (OPS-06).
  until ssh "$new" "curl -fsS -o /dev/null https://$site/"; do
    tries=$((tries + 1)); [ "$tries" -lt 20 ] || fail "https://$site does not answer from $new: journalctl -u caddy there"
    sleep "$poll"
  done
  echo
  echo "Done: https://$site runs on $address. Set DEPLOY_HOST to deploy@$address (docs/SERVER.md section 4)."
}
# DEL-25: the signed files of both download doors, from the old server's running release to the new one's. They are in no
# backup, and main cannot build an old version again. All or nothing: they take their place only when every file is there.
copy_agent_files() {
  local folders
  folders=$(ssh "$old" 'cd "$(readlink -f /opt/dalan/current)" && for folder in agent agent-v3; do [ ! -f "$folder/manifest.json" ] || printf "%s " "$folder"; done')
  [[ "$folders" =~ ^((agent|agent-v3)\ )*$ ]] || fail "No agent folders from $old: '$folders'"
  if [ -z "$folders" ]; then echo "No signed agent files on $old"; return 0; fi
  echo "The signed agent files: $folders"
  # The build's lock: the new server's own build reads these folders.
  ssh "$old" "tar -C \"\$(readlink -f /opt/dalan/current)\" -cf - $folders" | ssh "$new" 'set -e
    exec 9< /opt/dalan/pull.lock; flock -w 1200 9
    release=$(readlink -f /opt/dalan/current); part="$release/agent-move"
    rm -rf "$part"; mkdir "$part"
    tar -C "$part" --no-same-owner -xf -
    chown -R deploy:deploy "$part"
    for folder in agent agent-v3; do
      if [ -f "$part/$folder/manifest.json" ]; then rm -rf "$release/$folder"; mv "$part/$folder" "$release/$folder"; fi
    done
    rm -rf "$part"'
}
install_dalan() { bash "${INSTALL_SH:-$here/install.sh}" "$new" "$site" "$api" "$work/deploy.pub"; }

case "$step" in
  prepare)
    deploy_key
    install_dalan
    echo "The old server's GitHub key"
    ssh "$old" 'tar -C /home/deploy/.ssh -cf - github github.pub' \
      | ssh "$new" 'tar -C /home/deploy/.ssh --no-same-owner -xf - && chown deploy:deploy /home/deploy/.ssh/github /home/deploy/.ssh/github.pub && chmod 600 /home/deploy/.ssh/github'
    echo "The first build on $new (about 10 to 20 minutes)"
    ssh "$new" 'rm -f /opt/dalan/pull-failed; systemctl start --no-block dalan-pull.service'
    waited=0
    until ssh "$new" 'test -e /opt/dalan/current && curl -fsS http://127.0.0.1:5000/health'; do
      if ssh "$new" 'test -s /opt/dalan/pull-failed'; then
        ssh "$new" 'journalctl -u dalan-pull -n 40 --no-pager' >&2 || true
        fail "The build on $new failed (the journal is above)"
      fi
      [ "$waited" -lt "${BUILD_WAIT_SECONDS:-2400}" ] || fail "No release on $new after $waited s: journalctl -u dalan-pull there"
      sleep "$poll"; waited=$((waited + poll))
    done
    echo
    echo "Ready: $new runs main with an empty database. Next: run this workflow with step cutover."
    ;;
  cutover)
    ssh "$new" 'test -e /opt/dalan/current' || fail "$new has no release yet: run this workflow with step prepare first"
    [ -z "${ARVAN_API_KEY:-}" ] || dns_check
    deploy_key
    copy_agent_files
    echo "The old server stops"
    old_stopped=1
    ssh "$old" 'systemctl disable --now dalan-pull.timer && systemctl stop dalan-pull.service dalan.service'
    echo "The last backup"
    name=$(ssh "$old" '/opt/dalan/tools/backup.sh >&2 && basename "$(ls -t /var/backups/dalan/dalan-*.tar.gz | head -n 1)"')
    [[ "$name" =~ ^dalan-[A-Za-z0-9-]+\.tar\.gz$ ]] || fail "No backup name from $old: '$name'"
    ssh "$old" "cat /var/backups/dalan/$name" \
      | ssh "$new" "cat > /var/backups/dalan/$name && chown root:dalan /var/backups/dalan/$name && chmod 640 /var/backups/dalan/$name"
    echo "Restore $name on $new"
    ssh "$new" "/opt/dalan/tools/restore.sh $name"
    install_dalan
    tries=0
    until ssh "$new" 'curl -fsS http://127.0.0.1:5000/ready'; do
      tries=$((tries + 1)); [ "$tries" -lt 10 ] || fail "$new is not ready after the restore: journalctl -u dalan there"
      sleep "$poll"
    done
    if [ -n "${ARVAN_API_KEY:-}" ]; then
      dns_switch
      old_stopped=
      finish
    else
      old_stopped=
      echo
      echo "Moved: $new has the data of $old, whose Dalan stays stopped. Next: point the DNS records to the new server,"
      echo "then run this workflow with step finish (docs/SERVER.md section 4)."
    fi
    ;;
  install)
    [ -n "${DEPLOY_PUB:-}" ] || fail "install needs DEPLOY_PUB (the public key of DEPLOY_SSH_KEY)"
    deploy_key
    install_dalan
    ssh "$new" 'rm -f /opt/dalan/pull-failed; systemctl start --no-block dalan-pull.service'
    echo
    echo "Installed. Add this key on GitHub (Settings, Deploy keys, read-only); the first build starts within a minute:"
    ssh "$new" 'cat /home/deploy/.ssh/github.pub'
    ;;
  dns)
    [ -n "${ARVAN_API_KEY:-}" ] || fail "dns needs ARVAN_API_KEY"
    dns_check
    dns_switch
    finish
    ;;
  finish) finish ;;
  status)
    ssh "$new" 'readlink /opt/dalan/current || echo "no release yet"; cat /opt/dalan/pull-failed 2>/dev/null && echo "(this commit failed to build)"
      journalctl -u dalan-pull -n 15 --no-pager -o cat; echo; curl -fsS http://127.0.0.1:5000/health' \
      || fail "Dalan on $new does not answer /health yet"
    ;;
  *) fail "The step is prepare, cutover, install, dns, finish or status, not '$step'" ;;
esac
