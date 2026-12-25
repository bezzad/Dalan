#!/usr/bin/env bash
# Rule: OPS-24
# The server-move workflow and deploy/move.sh with a fake ssh and a fake install.sh.
set -euo pipefail
repo="$(cd "$(dirname "$0")/../.." && pwd)"
workflow="$repo/.github/workflows/server-move.yml"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
mkdir "$tmp/bin"

for line in 'workflow_dispatch:' 'options: [prepare, cutover, install, dns, finish, status]' 'group: deploy-production' 'cancel-in-progress: false' \
            'secrets.SERVER_ROOT_SSH_KEY' 'secrets.DEPLOY_KNOWN_HOSTS' 'secrets.DEPLOY_HOST' 'secrets.ARVAN_API_KEY' \
            'bash deploy/ci-ssh.sh "root@$old" "root@$NEW_SERVER"' 'bash deploy/move.sh "$STEP" "$OLD" "$NEW"'; do
  grep -qF -- "$line" "$workflow" || fail "the workflow has no: $line"
done
grep -q '^  push:' "$workflow" && fail "a move may run only by hand"
grep -q '\${{ inputs\.[a-z_]* }}' <(grep -n 'run:' -A3 "$workflow") && fail "an input goes into a script only through env"
grep -qE '[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+' "$workflow" && fail "no server address in the workflow"
grep -q 'continue-on-error\|StrictHostKeyChecking no\|ssh-keyscan "' "$workflow" "$repo/deploy/move.sh" && fail "no ignored step, no host key trusted on first use"
echo "PASS OPS-24 the workflow runs only by hand, one at a time with the deploy, with pinned host keys of both servers"

# Fake ssh: logs "<target> <command>"; answers by the command; reads stdin when the command writes a file.
cat > "$tmp/bin/ssh" <<SH
#!/bin/bash
target="\$1"; shift; cmd="\$*"
echo "\$target \$cmd" >> "$tmp/ssh.log"
case "\$cmd" in
  *'cat /home/deploy/.ssh/authorized_keys'*) echo 'ssh-ed25519 AAAA ci-deploy' ;;
  *'-cf - github'*) echo 'key data' ;;
  *'-xf -'*|*'cat > /var/backups'*) cat > /dev/null ;;
  *'test -s /opt/dalan/pull-failed'*) exit 1 ;;
  *'test -e /opt/dalan/current && curl'*) [ -e "$tmp/built" ] && echo ok && exit 0; touch "$tmp/built"; exit 1 ;;
  *'test -e /opt/dalan/current'*) exit \$(cat "$tmp/current.code") ;;
  *backup.sh*) echo dalan-2026-11-29-2000.tar.gz ;;
  *'cat /var/backups/dalan/'*) echo archive ;;
  *restore.sh*) exit \$(cat "$tmp/restore.code") ;;
  *getent*) echo "\$(cat "$tmp/dns")" ;;
esac
exit 0
SH
chmod +x "$tmp/bin/ssh"
printf '#!/bin/sh\necho "install $*" >> %s/ssh.log\ncp "$4" %s/deploy.pub.sent\n' "$tmp" "$tmp" > "$tmp/install.sh"
run() { : > "$tmp/ssh.log"; PATH="$tmp/bin:$PATH" INSTALL_SH="$tmp/install.sh" POLL_SECONDS=0 \
  bash "$repo/deploy/move.sh" "$1" root@198.51.100.1 root@203.0.113.10 dalanet.ir api.dalanet.ir > "$tmp/out" 2>&1; }
echo 0 > "$tmp/current.code"; echo 0 > "$tmp/restore.code"
order() { grep -n -F -- "$1" "$tmp/ssh.log" | head -n 1 | cut -d: -f1; }

run prepare || fail "prepare failed: $(cat "$tmp/out")"
grep -qx 'install root@203.0.113.10 dalanet.ir api.dalanet.ir .*' "$tmp/ssh.log" || fail "install.sh did not run on the new server"
[ "$(cat "$tmp/deploy.pub.sent")" = 'ssh-ed25519 AAAA ci-deploy' ] || fail "the new server did not get the old deploy key"
grep -q '^root@198.51.100.1 tar -C /home/deploy/.ssh -cf - github github.pub' "$tmp/ssh.log" || fail "the old GitHub key was not read"
grep -q '^root@203.0.113.10 .*chown deploy:deploy /home/deploy/.ssh/github' "$tmp/ssh.log" || fail "the GitHub key is not the deploy user's"
grep -q '^root@203.0.113.10 .*systemctl start --no-block dalan-pull.service' "$tmp/ssh.log" || fail "the first build did not start"
grep -q '^root@198.51.100.1 .*systemctl' "$tmp/ssh.log" && fail "prepare touched the old server's services"
echo "PASS OPS-24 prepare: install.sh with the old keys and the first build on the new server; the old server runs on"

run cutover || fail "cutover failed: $(cat "$tmp/out")"
[ "$(order 'root@198.51.100.1 systemctl disable --now dalan-pull.timer && systemctl stop dalan-pull.service dalan.service')" -lt "$(order backup.sh)" ] \
  || fail "the backup was made before Dalan stopped on the old server"
[ "$(order 'restore.sh dalan-2026-11-29-2000.tar.gz')" -lt "$(order 'install root@203.0.113.10')" ] || fail "install.sh did not run after the restore"
grep -q '^root@203.0.113.10 cat > /var/backups/dalan/dalan-2026-11-29-2000.tar.gz' "$tmp/ssh.log" || fail "the backup did not reach the new server"
grep -q 'systemctl start dalan.service' "$tmp/ssh.log" && fail "the old server started again after a good move"
echo "PASS OPS-24 cutover: the old server stops, then its last backup is restored on the new server"

echo 1 > "$tmp/restore.code"
run cutover && fail "a failed restore passed"
grep -q '^root@198.51.100.1 systemctl start dalan.service; systemctl enable --now dalan-pull.timer' "$tmp/ssh.log" || fail "the old server did not start again"
echo 0 > "$tmp/restore.code"; echo 1 > "$tmp/current.code"
run cutover && fail "a cutover without a release passed"
grep -q 'step prepare first' "$tmp/out" || fail "no clear message: $(cat "$tmp/out")"
grep -q '^root@198.51.100.1 systemctl' "$tmp/ssh.log" && fail "the old server stopped though the new one has no release"
echo "PASS OPS-24 a failed cutover starts the old server again; without a release it does not stop it"

echo 80.244.7.112 > "$tmp/dns"
run finish && fail "finish passed while the DNS points elsewhere"
grep -q 'dalanet.ir points to .80.244.7.112., not 203.0.113.10' "$tmp/out" || fail "no clear DNS message: $(cat "$tmp/out")"
echo 203.0.113.10 > "$tmp/dns"
run finish || fail "finish failed: $(cat "$tmp/out")"
grep -q '^root@203.0.113.10 systemctl restart caddy.service' "$tmp/ssh.log" || fail "Caddy did not restart"
grep -q '^root@203.0.113.10 curl -fsS -o /dev/null https://dalanet.ir/$' "$tmp/ssh.log" || fail "the front page was not checked (not /health: it is 404 from outside)"
echo "PASS OPS-24 finish: only after the DNS points to the new server; Caddy restarts and the site answers"

# ci-ssh.sh with both servers: one config for both, and a host key for each.
printf '#!/bin/sh\necho "ssh $*" >> %s/ci.log\n' "$tmp" > "$tmp/bin/ssh"
ci() { PATH="$tmp/bin:$PATH" SSH_DIR="$tmp/ssh" SSH_RETRY_SECONDS=0 SSH_KEY=key KNOWN_HOSTS="$1" \
  bash "$repo/deploy/ci-ssh.sh" root@198.51.100.1 root@203.0.113.10 > "$tmp/out" 2>&1; }
ci $'198.51.100.1 ssh-ed25519 AAAA\n203.0.113.10 ssh-ed25519 BBBB' || fail "two servers failed: $(cat "$tmp/out")"
grep -qx 'Host 198.51.100.1 203.0.113.10' "$tmp/ssh/config" || fail "the config is not for both servers"
[ "$(wc -l < "$tmp/ci.log")" = 2 ] || fail "not both servers were checked"
ci '198.51.100.1 ssh-ed25519 AAAA' && fail "a new server with no pinned host key passed"
grep -q 'DEPLOY_KNOWN_HOSTS has no key for 203.0.113.10' "$tmp/out" || fail "no clear message: $(cat "$tmp/out")"
echo "PASS OPS-24 ci-ssh.sh checks both servers, each with a pinned host key"

# cutover with ARVAN_API_KEY: the A records with the old address get the new one, then finish.
cat > "$tmp/bin/ssh" <<SH
#!/bin/bash
target="\$1"; shift; cmd="\$*"
echo "\$target \$cmd" >> "$tmp/ssh.log"
case "\$cmd" in
  *'cat /home/deploy/.ssh/authorized_keys'*) echo 'ssh-ed25519 AAAA ci-deploy' ;;
  *'cat > /var/backups'*) cat > /dev/null ;;
  *backup.sh*) echo dalan-2026-11-29-2000.tar.gz ;;
  *'cat /var/backups/dalan/'*) echo archive ;;
  *getent*) [ -e "$tmp/switched" ] && echo 203.0.113.10 || echo 198.51.100.1 ;;
esac
exit 0
SH
cat > "$tmp/bin/curl" <<SH
#!/bin/bash
echo "curl \$*" >> "$tmp/curl.log"
case "\$*" in
  *'-X PUT'*) touch "$tmp/switched"; [ -e "$tmp/put.fail" ] && exit 22; exit 0 ;;
  *'/domains/dalanet.ir/dns-records?'*) cat "$tmp/zone-site.json" ;;
  *'/domains/dalans.ir/dns-records?'*) echo '{"data":[{"id":"s1","type":"a","name":"*","ttl":120,"cloud":false,"value":[{"ip":"198.51.100.1","port":null,"weight":100,"country":""}]}]}' ;;
esac
SH
chmod +x "$tmp/bin/curl"
cat > "$tmp/zone-site.json" <<'JSON'
{"data":[
 {"id":"r1","type":"a","name":"@","ttl":120,"cloud":false,"upstream_https":"default","value":[{"ip":"198.51.100.1","port":null,"weight":100,"country":""}]},
 {"id":"r2","type":"a","name":"api","ttl":120,"cloud":false,"value":[{"ip":"198.51.100.1","port":null,"weight":100,"country":""}]},
 {"id":"r3","type":"a","name":"mail","ttl":120,"cloud":false,"value":[{"ip":"192.0.2.7"}]},
 {"id":"r4","type":"txt","name":"@","ttl":120,"value":{"text":"v=spf1 a -all"}}]}
JSON
arvan_run() { : > "$tmp/ssh.log"; : > "$tmp/curl.log"; rm -f "$tmp/switched"
  PATH="$tmp/bin:$PATH" INSTALL_SH="$tmp/install.sh" POLL_SECONDS=0 ARVAN_API_KEY='Apikey k' SITES_DOMAIN=dalans.ir \
  bash "$repo/deploy/move.sh" cutover root@198.51.100.1 root@203.0.113.10 dalanet.ir api.dalanet.ir > "$tmp/out" 2>&1; }
arvan_run || fail "cutover with DNS failed: $(cat "$tmp/out")"
[ "$(grep -c -- '-X PUT' "$tmp/curl.log")" = 3 ] || fail "not the three A records with the old address: $(cat "$tmp/curl.log")"
for id in dalanet.ir/dns-records/r1 dalanet.ir/dns-records/r2 dalans.ir/dns-records/s1; do
  grep -- '-X PUT' "$tmp/curl.log" | grep -q "$id" || fail "record $id not changed"
done
grep -- '-X PUT' "$tmp/curl.log" | grep -q 'r3\|r4' && fail "a record without the old address was changed"
grep -q '"ip":"203.0.113.10"' "$tmp/curl.log" || fail "the new address was not sent"
grep -q '"cloud":false' "$tmp/curl.log" || fail "the CDN must stay off"
grep -q 'Authorization: Apikey k' "$tmp/curl.log" || fail "no ArvanCloud key"
grep -q '^root@203.0.113.10 systemctl restart caddy.service' "$tmp/ssh.log" || fail "finish did not run after the DNS moved"
grep -q 'systemctl start dalan.service' "$tmp/ssh.log" && fail "the old server started again after a good move"
echo "PASS OPS-24 cutover moves the A records that hold the old address at ArvanCloud, then finishes"

touch "$tmp/put.fail"
arvan_run && fail "a refused DNS change passed"
grep -q '^root@198.51.100.1 systemctl start dalan.service' "$tmp/ssh.log" || fail "the old server did not start again"
rm -f "$tmp/put.fail"
printf '{"data":[]}' > "$tmp/zone-site.json"
arvan_run && fail "a zone with no record of the old server passed"
grep -q '^root@198.51.100.1 systemctl' "$tmp/ssh.log" && fail "the old server stopped though DNS cannot move"
echo "PASS OPS-24 a refused DNS change starts the old server again; with no record to move the old server is not touched"

# install and dns: the new server only, for the owner's own backup.
grep -qF 'bash deploy/ci-ssh.sh "root@$NEW_SERVER"' "$workflow" || fail "install and dns must not need the old server"
grep -qF 'ssh-keygen -y -f "$RUNNER_TEMP/deploy-key"' "$workflow" || fail "install must take the deploy key from DEPLOY_SSH_KEY"
cat > "$tmp/bin/ssh" <<SH
#!/bin/bash
target="\$1"; shift; cmd="\$*"
echo "\$target \$cmd" >> "$tmp/ssh.log"
case "\$cmd" in
  *'cat /home/deploy/.ssh/github.pub'*) echo 'ssh-ed25519 GGGG dalan-pull@dalanet.ir' ;;
  *getent*) [ -e "$tmp/switched" ] && echo 203.0.113.10 || echo 198.51.100.1 ;;
esac
exit 0
SH
own() { : > "$tmp/ssh.log"; : > "$tmp/curl.log"; rm -f "$tmp/switched"
  PATH="$tmp/bin:$PATH" INSTALL_SH="$tmp/install.sh" POLL_SECONDS=0 SITES_DOMAIN=dalans.ir "$@" > "$tmp/out" 2>&1; }
own env DEPLOY_PUB='ssh-ed25519 DDDD ci' bash "$repo/deploy/move.sh" install root@198.51.100.1 root@203.0.113.10 dalanet.ir api.dalanet.ir \
  || fail "install failed: $(cat "$tmp/out")"
[ "$(cat "$tmp/deploy.pub.sent")" = 'ssh-ed25519 DDDD ci' ] || fail "install did not use DEPLOY_PUB"
grep -q 'ssh-ed25519 GGGG dalan-pull@dalanet.ir' "$tmp/out" || fail "the new GitHub key was not printed"
grep -q '^root@198.51.100.1' "$tmp/ssh.log" && fail "install logged in to the old server"
cp "$tmp/zone-site.json" "$tmp/zone-empty.json"
cat > "$tmp/zone-site.json" <<'JSON'
{"data":[{"id":"r1","type":"a","name":"@","ttl":120,"cloud":false,"value":[{"ip":"198.51.100.1"}]}]}
JSON
own env ARVAN_API_KEY='Apikey k' bash "$repo/deploy/move.sh" dns root@198.51.100.1 root@203.0.113.10 dalanet.ir api.dalanet.ir \
  || fail "dns failed: $(cat "$tmp/out")"
[ "$(grep -c -- '-X PUT' "$tmp/curl.log")" = 2 ] || fail "dns did not move the records: $(cat "$tmp/curl.log")"
grep -q '^root@198.51.100.1' "$tmp/ssh.log" && fail "dns logged in to the old server"
grep -q '^root@203.0.113.10 systemctl restart caddy.service' "$tmp/ssh.log" || fail "dns did not finish"
echo "PASS OPS-24 install and dns work on the new server only, with the deploy key from DEPLOY_SSH_KEY"

own bash "$repo/deploy/move.sh" status root@198.51.100.1 root@203.0.113.10 dalanet.ir api.dalanet.ir || fail "status failed: $(cat "$tmp/out")"
grep -qF 'curl -fsS http://127.0.0.1:5000/health' "$tmp/ssh.log" || fail "status did not ask /health"
grep -q '^root@198.51.100.1' "$tmp/ssh.log" && fail "status logged in to the old server"
echo "PASS OPS-24 status shows the new server's build and health, without the old server"

# The workflow's first step after the move: DEPLOY_HOST is already the new server.
guard="$tmp/guard"; mkdir -p "$guard/deploy"
printf 'echo "ci-ssh $*"\n' > "$guard/deploy/ci-ssh.sh"
awk '/name: SSH keys and the host keys/ {on=1} on && /run: \|/ {run=1; next} run && /^      - name:/ {exit} run {sub(/^          /, ""); print}' \
  "$workflow" > "$guard/step.sh"
guard_run() { (cd "$guard" && GITHUB_ENV="$guard/env" DEPLOY_HOST=deploy@203.0.113.10 NEW_SERVER=203.0.113.10 STEP="$1" bash step.sh) > "$tmp/out" 2>&1; }
for step in status finish; do guard_run "$step" || fail "$step stopped after the move: $(cat "$tmp/out")"; done
grep -qF 'ci-ssh root@203.0.113.10' "$tmp/out" || fail "status did not reach the new server"
for step in prepare cutover install dns; do guard_run "$step" && fail "$step ran though the move is done"; done
grep -qF 'the move is done' "$tmp/out" || fail "no reason for a refused step"
echo "PASS OPS-24 after the move, status and finish still run and the other steps stop"

# Rule: DEL-25
# cutover takes the signed agent files of both doors to the new server, before the old one stops. Here the fake ssh runs the
# commands of the copy (they read where current points), each server in a folder of its own.
cat > "$tmp/bin/ssh" <<SH
#!/bin/bash
target="\$1"; shift; cmd="\$*"
server="$tmp/\${target#root@}"
echo "\$target \$cmd" | tr '\n' ' ' >> "$tmp/ssh.log"; echo >> "$tmp/ssh.log"
case "\$cmd" in
  *'readlink -f /opt/dalan/current'*) exec bash -c "\${cmd//\/opt\/dalan/\$server}" ;;
  *'cat /home/deploy/.ssh/authorized_keys'*) echo 'ssh-ed25519 AAAA ci-deploy' ;;
  *'cat > /var/backups'*) cat > /dev/null ;;
  *backup.sh*) echo dalan-2026-11-29-2000.tar.gz ;;
  *'cat /var/backups/dalan/'*) echo archive ;;
esac
exit 0
SH
printf '#!/bin/sh\necho "$*" >> %s/chown.log\n' "$tmp" > "$tmp/bin/chown"; chmod +x "$tmp/bin/chown"
servers() {
  rm -rf "$tmp/198.51.100.1" "$tmp/203.0.113.10" "$tmp/chown.log"
  for ip in 198.51.100.1 203.0.113.10; do
    mkdir -p "$tmp/$ip/releases/r/agent"; ln -s "$tmp/$ip/releases/r" "$tmp/$ip/current"; : > "$tmp/$ip/pull.lock"
  done
  echo own > "$tmp/203.0.113.10/current/agent/dalan-linux-x64"
  for door in agent:2.230.0 agent-v3:3.0.0; do
    mkdir -p "$tmp/198.51.100.1/current/${door%:*}"
    echo "signed ${door#*:}" > "$tmp/198.51.100.1/current/${door%:*}/dalan-linux-x64"
    echo "{\"version\":\"${door#*:}\"}" > "$tmp/198.51.100.1/current/${door%:*}/manifest.json"
    echo sig > "$tmp/198.51.100.1/current/${door%:*}/manifest.sig"
  done
}
servers
run cutover || fail "cutover with agent files failed: $(cat "$tmp/out")"
for folder in agent agent-v3; do
  diff -r "$tmp/198.51.100.1/current/$folder" "$tmp/203.0.113.10/current/$folder" > "$tmp/diff" 2>&1 || fail "$folder did not reach the new server: $(cat "$tmp/diff")"
done
[ "$(ls -A "$tmp/203.0.113.10/releases/r" | tr '\n' ' ')" = "agent agent-v3 " ] || fail "the copy left something: $(ls -A "$tmp/203.0.113.10/releases/r")"
grep -q 'deploy:deploy' "$tmp/chown.log" || fail "the files are not the deploy user's: the next build could not replace them"
[ "$(grep -n 'agent-v3' "$tmp/ssh.log" | tail -n 1 | cut -d: -f1)" -lt "$(order 'systemctl stop dalan-pull.service dalan.service')" ] || fail "the old server stopped before the copy"
echo "PASS OPS-24 DEL-25 cutover takes the signed files of both doors, before the old server stops"

servers; rm -rf "$tmp/198.51.100.1/releases/r/agent-v3"
run cutover || fail "cutover with an empty v3 door failed: $(cat "$tmp/out")"
grep -q 2.230.0 "$tmp/203.0.113.10/current/agent/manifest.json" || fail "the old door did not reach the new server"
[ ! -e "$tmp/203.0.113.10/current/agent-v3" ] || fail "an empty v3 door is not empty after the move"
rm -rf "$tmp/198.51.100.1/releases/r/agent"/manifest.*
run cutover || fail "cutover with no signed files failed: $(cat "$tmp/out")"
echo "PASS OPS-24 DEL-25 an empty v3 door stays empty; no signed files is no error"

# The copy breaks half way: nothing is stopped and nothing is replaced.
servers
printf '#!/bin/bash\ncase "$*" in *-cf*) %s "$@" | head -c 700; exit 1 ;; esac\nexec %s "$@"\n' "$(command -v tar)" "$(command -v tar)" > "$tmp/bin/tar"; chmod +x "$tmp/bin/tar"
run cutover && fail "a broken copy passed"
rm "$tmp/bin/tar"
grep -q '^root@198.51.100.1 systemctl' "$tmp/ssh.log" && fail "the old server stopped though the copy broke"
[ "$(cat "$tmp/203.0.113.10/current/agent/dalan-linux-x64")" = own ] && [ ! -e "$tmp/203.0.113.10/current/agent-v3" ] || fail "a broken copy changed the new server"
echo "PASS OPS-24 DEL-25 a broken copy stops the move before anything changed"
