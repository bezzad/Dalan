#!/usr/bin/env bash
# DEL-26: keeps the agent files of the bridge version in the GitHub Release of its tag (agent-v<version>): once the console
# leaves this repository, they cannot be built again. Run by .github/workflows/agent-keep.yml after each agent release, on
# the released commit. A commit is the bridge when it has the file agent/BRIDGE; for any other nothing happens.
# The files come from the site's old download door (AGT-40), so what is kept is what users get, and only when the signature,
# every hash and the version are right.
# Usage: scripts/keep-bridge.sh <site url>
# Settings (environment): CHECK=1 reads and checks the files of a normal version too, and keeps nothing (a run by hand).
#   GH_TOKEN and GH_REPO for gh. KEEP_ROOT (the checkout) for tests only.
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
root="${KEEP_ROOT:-$here}"
site="${1:?site url}"; site="${site%/}"
fail() { echo "::error title=The bridge is not kept::$*" >&2; exit 1; }

bridge=false; [ ! -e "$root/agent/BRIDGE" ] || bridge=true
version=$(bash "$here/deploy/version.sh" "$root" HEAD agent); version="${version#v}"
if ! $bridge && [ -z "${CHECK:-}" ]; then echo "$version is not the bridge: nothing to keep"; exit 0; fi
[ "${version%%.*}" -lt 3 ] || fail "$version is marked as the bridge (agent/BRIDGE), but the bridge is a 2.x"

work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
files=(dalan-linux-arm64 dalan-linux-x64 dalan-macos-arm64 dalan-macos-x64 dalan-windows-arm64.exe dalan-windows-x64.exe)
for file in manifest.json manifest.sig "${files[@]}"; do
  curl -fsS --retry 5 --retry-all-errors --connect-timeout 30 --max-time 600 -o "$work/$file" "$site/downloads/$file" || fail "$site does not give $file"
done
sed -nE '/BEGIN PUBLIC KEY/,/END PUBLIC KEY/ s/^ *//p' "$root/agent/Dalan.Agent/ReleaseManifest.cs" > "$work/public.pem"
openssl dgst -sha256 -verify "$work/public.pem" -signature "$work/manifest.sig" "$work/manifest.json" > /dev/null || fail "the signature of the manifest is wrong"
served=$(jq -r .version "$work/manifest.json")
[ "$served" = "$version" ] || fail "the site gives $served, not $version"
for file in "${files[@]}"; do
  [ "$(jq -r --arg file "$file" '.files[$file]' "$work/manifest.json")" = "$(sha256sum "$work/$file" | cut -d' ' -f1)" ] || fail "$file is not the signed one"
done
echo "The site gives the signed files of $version"
$bridge || { echo "It is not the bridge: nothing to keep"; exit 0; }

tag="agent-v$version"
assets=("${files[@]/#/$work/}" "$work/manifest.json" "$work/manifest.sig")
# gh makes a draft, sends the files, then publishes it. A second run completes a Release that is there.
if gh release view "$tag" > /dev/null 2>&1; then
  gh release upload "$tag" "${assets[@]}" --clobber
else
  gh release create "$tag" "${assets[@]}" --verify-tag --latest=false --title "dalan $version" \
    --notes "The last full version of dalan, with the console inside. Its files are signed: manifest.json, manifest.sig."
fi
echo "Kept in the Release $tag"
