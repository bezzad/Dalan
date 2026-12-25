#!/usr/bin/env bash
# Rule: DEL-26
# scripts/keep-bridge.sh with a fake site and a fake gh: only a commit marked as the bridge is kept, and only whole signed files.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
script="$root/scripts/keep-bridge.sh"
workflow="$root/.github/workflows/agent-keep.yml"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
mkdir "$tmp/bin" "$tmp/site"
[ -f "$script" ] || fail "there is no scripts/keep-bridge.sh"

# A repository whose agent is 2.1.0, with a test key in the agent's code.
openssl ecparam -name prime256v1 -genkey -noout 2>/dev/null | openssl pkcs8 -topk8 -nocrypt -out "$tmp/key.pem"
repo="$tmp/repo"; git init -q -b main "$repo"; mkdir -p "$repo/agent/Dalan.Agent"
commit() { git -C "$repo" add -A && git -C "$repo" -c user.name=t -c user.email=t@t commit -qm c; }
echo 2 > "$repo/agent/VERSION"; commit
{ echo 'public const string PublicKey = """'; openssl ec -in "$tmp/key.pem" -pubout 2>/dev/null | sed 's/^/        /'; echo '        """;'; } \
  > "$repo/agent/Dalan.Agent/ReleaseManifest.cs"; commit

files="dalan-linux-arm64 dalan-linux-x64 dalan-macos-arm64 dalan-macos-x64 dalan-windows-arm64.exe dalan-windows-x64.exe"
site() { rm -f "$tmp/site"/*; for file in $files; do echo "$file" > "$tmp/site/$file"; done
  AGENT_SIGNING_KEY="$(cat "$tmp/key.pem")" bash "$root/scripts/sign-agent.sh" "$tmp/site" "$1" > /dev/null; }
# The fake curl serves the old door only.
cat > "$tmp/bin/curl" <<SH
#!/bin/bash
while [ \$# -gt 0 ]; do case "\$1" in -o) out="\$2"; shift ;; https://dalan.test/downloads/*) url="\$1" ;; esac; shift; done
echo "\$url" >> "$tmp/curl.log"
cp "$tmp/site/\${url#https://dalan.test/downloads/}" "\$out"
SH
cat > "$tmp/bin/gh" <<SH
#!/bin/bash
echo "gh \$*" >> "$tmp/gh.log"
[ "\$2" != view ] || [ -e "$tmp/exists" ]
SH
chmod +x "$tmp/bin/"*
keep() { : > "$tmp/gh.log"; : > "$tmp/curl.log"; PATH="$tmp/bin:$PATH" KEEP_ROOT="$repo" "$@" bash "$script" https://dalan.test/ > "$tmp/out" 2>&1; }

site 2.1.0
keep env || fail "a normal version failed: $(cat "$tmp/out")"
[ ! -s "$tmp/gh.log" ] && [ ! -s "$tmp/curl.log" ] || fail "a normal version was read or kept: $(cat "$tmp/gh.log" "$tmp/curl.log")"
keep env CHECK=1 || fail "the check of a normal version failed: $(cat "$tmp/out")"
[ "$(wc -l < "$tmp/curl.log")" = 8 ] && [ ! -s "$tmp/gh.log" ] || fail "the check did not read the 8 files, or kept them"
echo "PASS DEL-26 a normal version is not kept; a run by hand only checks the site's files"

echo "The console's last full version" > "$repo/agent/BRIDGE"; commit; site 2.2.0
keep env || fail "the bridge failed: $(cat "$tmp/out")"
grep -q '^gh release create agent-v2.2.0 .*--verify-tag .*--latest=false' "$tmp/gh.log" || fail "no Release of the bridge: $(cat "$tmp/gh.log")"
for file in $files manifest.json manifest.sig; do grep -q "/$file" "$tmp/gh.log" || fail "$file is not kept"; done
touch "$tmp/exists"
keep env || fail "the bridge again failed: $(cat "$tmp/out")"
grep -q '^gh release upload agent-v2.2.0 .*--clobber' "$tmp/gh.log" || fail "a second run does not complete the Release"
grep -q 'release create' "$tmp/gh.log" && fail "a second run made a second Release"
rm "$tmp/exists"
echo "PASS DEL-26 the bridge's eight files are kept in the Release of its tag, also on a second run"

refused() { keep env && fail "$1 was kept"; ! grep -qE 'release (create|upload)' "$tmp/gh.log" || fail "$1 reached a Release"; }
echo changed > "$tmp/site/dalan-macos-x64"; refused "a changed file"
site 2.2.0; rm "$tmp/site/dalan-windows-arm64.exe"; refused "a release with a missing file"
site 2.2.0; sed -i 's/linux-x64/linux-x46/' "$tmp/site/manifest.json"; refused "a manifest with a wrong signature"
site 2.1.0; refused "another version"
echo 3 > "$repo/agent/VERSION"; commit; site 3.0.0; refused "a 3.x marked as the bridge"
echo "PASS DEL-26 a changed, missing or unsigned file, or another version, is never kept"

# The workflow: after each good agent release, only of this repository's main (never a fork's run), with no secret.
for line in 'workflow_run:' 'workflows: [agent-release]' 'types: [completed]' 'branches: [main]' "github.event.workflow_run.conclusion == 'success'" \
            'github.event.workflow_run.head_repository.full_name == github.repository' "github.event.workflow_run.event == 'push'" \
            'persist-credentials: false' 'git merge-base --is-ancestor HEAD origin/main' 'contents: write' 'bash scripts/keep-bridge.sh'; do
  grep -qF -- "$line" "$workflow" || fail "agent-keep has no: $line"
done
grep -q 'secrets\.' "$workflow" && fail "agent-keep reads a secret"
[ ! -e "$root/agent/BRIDGE" ] || [ "$(cut -d. -f1 "$root/agent/VERSION")" = 2 ] || fail "a 3.x agent is marked as the bridge"
echo "PASS DEL-26 agent-keep starts by itself after agent-release, with no secret"
