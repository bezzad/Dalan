#!/usr/bin/env bash
# Tests for deploy/deploy.sh with a fake server folder, a fake systemctl and a fake curl.
set -euo pipefail
deploy="$(cd "$(dirname "$0")/../.." && pwd)/deploy/deploy.sh"
fail() { echo "FAIL: $*"; exit 1; }
base=$(mktemp -d); trap 'rm -rf "$base"' EXIT

setup() {
  tmp=$(mktemp -d -p "$base")
  mkdir -p "$tmp/bin" "$tmp/server/releases" "$tmp/pkg"
  echo '#!/bin/sh' > "$tmp/pkg/Dalan.Host"
  chmod +x "$tmp/pkg/Dalan.Host"
  echo '{}' > "$tmp/pkg/appsettings.json"
  # Fake curl: ready only when the file "ready" exists. Logs every URL.
  cat > "$tmp/bin/curl" <<SH
#!/bin/sh
for a in "\$@"; do case "\$a" in http*) echo "\$a" >> "$tmp/curl.log";; esac; done
[ -f "$tmp/ready" ]
SH
  printf '#!/bin/sh\necho "$@" >> %s/systemctl.log\n' "$tmp" > "$tmp/bin/systemctl"
  for tool in git wget ssh scp; do printf '#!/bin/sh\necho %s >> %s/forbidden.log\nexit 1\n' "$tool" "$tmp" > "$tmp/bin/$tool"; done
  chmod +x "$tmp/bin/"*
  export PATH="$tmp/bin:$PATH" DEPLOY_HOST=local DEPLOY_DIR="$tmp/server" SYSTEMCTL="$tmp/bin/systemctl" \
         READY_WAIT_SECONDS=2 READY_URL=http://127.0.0.1:5000/ready KEEP_RELEASES=5 SSH_WAIT=0
}

current() { readlink "$tmp/server/current"; }

# Rule: DEL-04 healthy release
setup
touch "$tmp/ready"
bash "$deploy" "$tmp/pkg" v1 >/dev/null || fail "healthy deploy exited with error"
[ "$(current)" = "$tmp/server/releases/v1" ] || fail "current is $(current), want v1"
grep -qx "Dalan__Version=v1" "$tmp/server/releases/v1/version.env" || fail "version.env not written"
grep -qx "Dalan__Commit=v1" "$tmp/server/releases/v1/version.env" || fail "Dalan__Commit not written"
grep -q 'restart dalan' "$tmp/systemctl.log" || fail "service not restarted"
[ -x "$tmp/server/releases/v1/Dalan.Host" ] || fail "Dalan.Host is not executable"
echo "PASS DEL-04 healthy release"

# Rule: DEL-04 only changed files are sent: an unchanged file is a hard link to the current release
echo '{"changed":true}' > "$tmp/pkg/appsettings.json"
bash "$deploy" "$tmp/pkg" v1b >/dev/null || fail "second deploy failed"
[ "$tmp/server/releases/v1/Dalan.Host" -ef "$tmp/server/releases/v1b/Dalan.Host" ] || fail "unchanged file was copied, not linked"
grep -q changed "$tmp/server/releases/v1b/appsettings.json" || fail "changed file was not sent"
grep -q '{}' "$tmp/server/releases/v1/appsettings.json" || fail "the old release was changed"
echo "PASS DEL-04 only changed files are sent"

# Rule: DEL-04 broken release
rm "$tmp/ready"
if bash "$deploy" "$tmp/pkg" v2 >/dev/null 2>&1; then fail "broken deploy exited with success"; fi
[ "$(current)" = "$tmp/server/releases/v1b" ] || fail "current is $(current), want rollback to v1b"
[ "$(grep -c 'restart dalan' "$tmp/systemctl.log")" -eq 4 ] || fail "want 4 restarts (v1, v1b, v2, rollback)"
echo "PASS DEL-04 broken release rolls back"

# Rule: DEL-06 a release with no signed agent files (built on the owner's computer) keeps the running release's ones
setup
touch "$tmp/ready"
mkdir -p "$tmp/pkg/agent" && echo signed > "$tmp/pkg/agent/dalan-macos-arm64" && echo '{"version":"2.1.0"}' > "$tmp/pkg/agent/manifest.json"
bash "$deploy" "$tmp/pkg" s1 >/dev/null || fail "deploy with signed agent files failed"
rm -rf "$tmp/pkg/agent" && mkdir "$tmp/pkg/agent" && echo own > "$tmp/pkg/agent/dalan-linux-x64"
bash "$deploy" "$tmp/pkg" s2 >/dev/null || fail "deploy without signed agent files failed"
[ -f "$tmp/server/releases/s2/agent/manifest.json" ] && [ -f "$tmp/server/releases/s2/agent/dalan-macos-arm64" ] || fail "the signed agent files did not stay"
[ ! -e "$tmp/server/releases/s2/agent/dalan-linux-x64" ] || fail "an unsigned agent file came next to the signed ones"
echo '{"version":"2.2.0"}' > "$tmp/pkg/agent/manifest.json"
bash "$deploy" "$tmp/pkg" s3 >/dev/null || fail "deploy with new signed agent files failed"
grep -q 2.2.0 "$tmp/server/releases/s3/agent/manifest.json" || fail "new signed agent files were replaced by the old ones"
echo "PASS DEL-06 the signed agent files stay"

# Rule: DEL-25 the v3 folder stays in the same way, on its own
mkdir -p "$tmp/pkg/agent-v3" && echo slim > "$tmp/pkg/agent-v3/dalan-linux-x64" && echo '{"version":"3.0.0"}' > "$tmp/pkg/agent-v3/manifest.json"
bash "$deploy" "$tmp/pkg" s4 >/dev/null || fail "deploy with a v3 folder failed"
rm -rf "$tmp/pkg/agent" "$tmp/pkg/agent-v3"
bash "$deploy" "$tmp/pkg" s5 >/dev/null || fail "deploy with no agent folder failed"
grep -q 2.2.0 "$tmp/server/releases/s5/agent/manifest.json" || fail "the old door did not stay"
grep -q 3.0.0 "$tmp/server/releases/s5/agent-v3/manifest.json" 2>/dev/null || fail "the v3 door did not stay"
grep -qx slim "$tmp/server/releases/s5/agent-v3/dalan-linux-x64" || fail "the v3 agent did not stay"
echo "PASS DEL-25 a release from another computer keeps both doors"

# Rule: DEL-05 keep the newest releases
setup
touch "$tmp/ready"
for i in 1 2 3 4 5 6; do mkdir -p "$tmp/server/releases/old$i"; touch -d "-$((10 - i)) hours" "$tmp/server/releases/old$i"; done
bash "$deploy" "$tmp/pkg" v7 >/dev/null || fail "deploy failed"
left=$(ls -1 "$tmp/server/releases" | sort | tr '\n' ' ')
[ "$left" = "old3 old4 old5 old6 v7 " ] || fail "kept releases: $left"
echo "PASS DEL-05 keeps the newest 5"

# Rule: DEL-05 never delete the current release, even when other folders look newer
# (for example after the server clock moved back).
setup
touch "$tmp/ready"
mkdir -p "$tmp/server/releases/future"
touch -d '+1 day' "$tmp/server/releases/future"
KEEP_RELEASES=1 bash "$deploy" "$tmp/pkg" v1 >/dev/null || fail "deploy failed"
[ -d "$tmp/server/releases/v1" ] || fail "current release was deleted"
echo "PASS DEL-05 current release is kept"

# Rule: DEL-06 the deploy script calls nothing but the local ready URL; no git, wget, ssh or scp
[ ! -f "$tmp/forbidden.log" ] || fail "forbidden tools called: $(cat "$tmp/forbidden.log")"
[ "$(sort -u "$tmp/curl.log")" = "http://127.0.0.1:5000/ready" ] || fail "curl called: $(sort -u "$tmp/curl.log")"
echo "PASS DEL-06 no pull from outside"

# Rule: DEL-07 the SSH connection is tried again when the link stalls, then every call reuses it
setup
touch "$tmp/ready"
# Fake ssh: the first two connection tries fail; after that it runs the command here, as the server would.
cat > "$tmp/bin/ssh" <<SH
#!/bin/bash
echo "\$*" >> "$tmp/ssh.log"
while [ \$# -gt 0 ]; do case "\$1" in -o|-l|-p) shift 2;; -O) exit 0;; -*) shift;; *) break;; esac; done
shift
if [ "\$*" = true ]; then
  n=\$(cat "$tmp/tries" 2>/dev/null || echo 0); echo \$((n + 1)) > "$tmp/tries"
  [ "\$n" -ge 2 ] || exit 255
fi
exec bash -c "\$*"
SH
chmod +x "$tmp/bin/ssh"
DEPLOY_HOST=deploy@server bash "$deploy" "$tmp/pkg" v1 >"$tmp/out" 2>&1 || fail "deploy failed after two stalled tries: $(tail -5 "$tmp/out")"
[ "$(current)" = "$tmp/server/releases/v1" ] || fail "current is $(current), want v1"
[ "$(cat "$tmp/tries")" -eq 3 ] || fail "want 3 connection tries, got $(cat "$tmp/tries")"
if grep -v -q 'ControlPath=' "$tmp/ssh.log"; then fail "an ssh call did not reuse the connection"; fi
echo "PASS DEL-07 SSH connection is tried again"

# Rule: DEL-07 the deploy stops when no try connects
setup
printf '#!/bin/sh\nexit 255\n' > "$tmp/bin/ssh"
chmod +x "$tmp/bin/ssh"
if DEPLOY_HOST=deploy@server SSH_TRIES=2 bash "$deploy" "$tmp/pkg" v1 >/dev/null 2>&1; then fail "deploy without SSH exited with success"; fi
[ ! -e "$tmp/server/current" ] || fail "current link changed without SSH"
echo "PASS DEL-07 no connection, no deploy"

# Rule: OPS-17 the shown version and the commit are two lines; the folder keeps the commit name
setup
touch "$tmp/ready"
bash "$deploy" "$tmp/pkg" 7207d600e166 v1.1.3 >/dev/null || fail "deploy with a shown version failed"
env_file="$tmp/server/releases/7207d600e166/version.env"
grep -qx "Dalan__Version=v1.1.3" "$env_file" || fail "shown version not written: $(cat "$env_file")"
grep -qx "Dalan__Commit=7207d600e166" "$env_file" || fail "commit not written: $(cat "$env_file")"
echo "PASS OPS-17 version.env has the shown version and the commit"

# Rule: OPS-17 a pull-deploy.sh installed before OPS-17 passes no shown version (or an old text): deploy.sh, from the
# commit's own detached checkout, works it out, so the footer shows it. Another folder keeps the given text.
setup
touch "$tmp/ready"
ln -sf "$(PATH=/usr/local/bin:/usr/bin:/bin command -v git)" "$tmp/bin/git"
src="$tmp/src"; git init -q -b main "$src"
mkdir -p "$src/deploy"
cp "$deploy" "$(dirname "$deploy")/version.sh" "$src/deploy/"
echo 1.1 > "$src/VERSION"
git -C "$src" add -A && git -C "$src" -c user.name=t -c user.email=t@t commit -qm one
echo x > "$src/a" && git -C "$src" add -A && git -C "$src" -c user.name=t -c user.email=t@t commit -qm two
sha=$(git -C "$src" rev-parse HEAD); git -C "$src" checkout -q --detach "$sha"
bash "$src/deploy/deploy.sh" "$tmp/pkg" "${sha::12}" >/dev/null || fail "deploy with no shown version failed"
grep -qx "Dalan__Version=v1.1.0" "$tmp/server/releases/${sha::12}/version.env" || fail "old copy, no version: $(cat "$tmp/server/releases/${sha::12}/version.env")"
git -C "$src" checkout -q main
bash "$src/deploy/deploy.sh" "$tmp/pkg" "${sha::11}" "2026.11.20-old" >/dev/null || fail "deploy from a checkout on a branch failed"
grep -qx "Dalan__Version=2026.11.20-old" "$tmp/server/releases/${sha::11}/version.env" || fail "a checkout on a branch changed the given text"
echo "PASS OPS-17 deploy.sh works out the shown version when an old installed pull-deploy.sh passes none"

# Rule: OPS-28 every deploy path passes the shown version: the server's own build and the fallback of docs/SERVER.md
root_dir="$(dirname "$deploy")/.."
grep -qF 'bash "$src/deploy/deploy.sh" "$out" "$version" "$shown"' "$root_dir/deploy/pull-deploy.sh" || fail "the server build does not pass the shown version"
grep -qF 'bash deploy/deploy.sh out manual-<name> "$(bash deploy/version.sh . HEAD)"' "$root_dir/docs/SERVER.md" || fail "the fallback command does not pass the shown version"
echo "PASS OPS-28 every deploy path passes the shown version"

# Rule: DEL-06 no GitHub workflow deploys the site: the server builds main itself (OPS-16)
workflows="$(dirname "$deploy")/../.github/workflows"
if grep -l 'deploy/deploy.sh' "$workflows"/*.yml; then fail "a workflow deploys the site"; fi
echo "PASS DEL-06 no workflow deploys the site"
