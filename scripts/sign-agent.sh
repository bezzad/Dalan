#!/usr/bin/env bash
# DEL-11: signs the agent files of a release. Writes <folder>/manifest.json ({"version", "files": {name: sha256}}) and
# <folder>/manifest.sig (DER ECDSA P-256 over SHA-256), with the private key in AGENT_SIGNING_KEY (a repository secret,
# only in the release run; never on the server). The agent checks it with its public key (ReleaseManifest.cs).
# Usage: AGENT_SIGNING_KEY="$(cat key.pem)" scripts/sign-agent.sh <agent folder> <version>
set -euo pipefail
folder="${1:?agent folder}"; version="${2:?version}"
[ -n "${AGENT_SIGNING_KEY:-}" ] || { echo "No AGENT_SIGNING_KEY: add the repository secret (docs/SERVER.md); a release is never unsigned." >&2; exit 1; }
[[ "$version" =~ ^[A-Za-z0-9.+_-]+$ ]] || { echo "Bad version: $version" >&2; exit 1; }

key=$(mktemp); trap 'rm -f "$key"' EXIT
(umask 077 && printf '%s\n' "$AGENT_SIGNING_KEY" > "$key")
json="{\"version\":\"$version\",\"files\":{"
first=true
for file in "$folder"/dalan-*; do
  [ -f "$file" ] || continue
  name=$(basename "$file")
  [[ "$name" =~ ^[A-Za-z0-9._-]+$ ]] || { echo "Bad file name: $name" >&2; exit 1; }
  $first || json+=","
  json+="\"$name\":\"$(sha256sum "$file" | cut -d' ' -f1)\""
  first=false
done
$first && { echo "No agent file in $folder" >&2; exit 1; }
printf '%s}}' "$json" > "$folder/manifest.json"
openssl dgst -sha256 -sign "$key" -out "$folder/manifest.sig" "$folder/manifest.json"
echo "Signed $(grep -o '"dalan-[^"]*"' "$folder/manifest.json" | wc -l) agent files of $version"
