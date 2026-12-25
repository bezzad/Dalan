#!/usr/bin/env bash
# Rule: CON-470
# Rule: DEL-23
# Publishes the program `console` with Native AOT for one system and runs it, like agent_smoke_test.sh does for `dalan`.
# Usage: tests/delivery/console_smoke_test.sh <output-folder> [rid, default linux-x64] [--no-run: built for another CPU]
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
out="${1:?output folder is required}"
rid="${2:-linux-x64}"
fail() { echo "FAIL: $*"; exit 1; }

dotnet publish "$root/agent/Dalan.Console/Dalan.Console.csproj" -c Release -r "$rid" -o "$out" -p:CopyOutputSymbolsToPublishDirectory=false
file=console; case "$rid" in win-*) file=console.exe ;; esac
[ -f "$out/$file" ] || fail "no console file"
extra=$(ls "$out" | grep -vx "$file" || true)
[ -z "$extra" ] || fail "the console is more than one file: $extra"

if [ "${3:-}" = --no-run ]; then
  kind=$(file -b "$out/$file")
  case "$rid" in *-arm64) want='arm64|aarch64|Aarch64' ;; *) want='x86-64|x86_64' ;; esac
  grep -qE "$want" <<< "$kind" || fail "the $rid file is not for its CPU: $kind"
  case "$rid" in osx-*) codesign --verify "$out/$file" || fail "the $rid file has no signature" ;; esac
  echo "PASS CON-470 one native console file for $rid (not run here)"; exit 0
fi
case "$rid" in
  linux-*) version=$(env -i PATH=/usr/bin:/bin HOME="$HOME" DOTNET_ROOT=/nonexistent "$out/$file" version) ;;
  *) version=$(DOTNET_ROOT=/nonexistent "$out/$file" version | tr -d '\r') ;;
esac
[[ "$version" =~ ^console\ [0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "console version said: $version"
echo "PASS CON-470 one native console file for $rid runs ($version)"
