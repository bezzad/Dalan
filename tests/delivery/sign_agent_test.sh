#!/usr/bin/env bash
# Rule: DEL-11
# scripts/sign-agent.sh: a manifest of every agent file, signed with the key in AGENT_SIGNING_KEY; no key, no release.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
openssl ecparam -name prime256v1 -genkey -noout 2>/dev/null | openssl pkcs8 -topk8 -nocrypt -out "$tmp/key.pem"
openssl ec -in "$tmp/key.pem" -pubout -out "$tmp/public.pem" 2>/dev/null
mkdir "$tmp/agent"
printf 'linux' > "$tmp/agent/dalan-linux-x64"
printf 'windows' > "$tmp/agent/dalan-windows-x64.exe"

if AGENT_SIGNING_KEY="" bash "$root/scripts/sign-agent.sh" "$tmp/agent" 1.2.3 2> "$tmp/err"; then fail "signed with no key"; fi
grep -q AGENT_SIGNING_KEY "$tmp/err" || fail "no word about the missing secret"

AGENT_SIGNING_KEY="$(cat "$tmp/key.pem")" bash "$root/scripts/sign-agent.sh" "$tmp/agent" 1.2.3 > /dev/null
openssl dgst -sha256 -verify "$tmp/public.pem" -signature "$tmp/agent/manifest.sig" "$tmp/agent/manifest.json" > /dev/null \
  || fail "the signature does not check"
linux=$(printf 'linux' | sha256sum | cut -d' ' -f1)
grep -qF "\"dalan-linux-x64\":\"$linux\"" "$tmp/agent/manifest.json" || fail "no hash of dalan-linux-x64: $(cat "$tmp/agent/manifest.json")"
grep -qF '"version":"1.2.3"' "$tmp/agent/manifest.json" || fail "no version"
grep -q manifest "$tmp/agent/manifest.json" && fail "the manifest names itself"
[ -z "$(find "$tmp/agent" -name '*.pem' -o -name '*key*')" ] || fail "a key file is left in the folder"
printf 'x' >> "$tmp/agent/manifest.json"
if openssl dgst -sha256 -verify "$tmp/public.pem" -signature "$tmp/agent/manifest.sig" "$tmp/agent/manifest.json" > /dev/null 2>&1; then
  fail "a changed manifest still checks"
fi
echo "PASS DEL-11 the release manifest is signed, and only a whole manifest checks"
