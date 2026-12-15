#!/usr/bin/env bash
# Rule: AGT-01
# Rule: DEL-13
# Rule: DEL-21
# Publishes the agent with Native AOT for one system and runs it. On Linux it runs with no .NET on PATH.
# Any trim or AOT warning fails the build (warnings are errors in Directory.Build.props).
# Usage: tests/delivery/agent_smoke_test.sh <output-folder> [rid, default linux-x64] [--no-run: built for another CPU]
# DEL-13: with DALAN_AGENT_VERSION (a release) the agent gets that version, and "dalan version" must print it.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
out="${1:?output folder is required}"
rid="${2:-linux-x64}"
fail() { echo "FAIL: $*"; exit 1; }

# ${versioned[@]+...}: macOS bash 3.2 calls an empty array unbound under set -u.
versioned=()
if [ -n "${DALAN_AGENT_VERSION:-}" ]; then
  [[ "$DALAN_AGENT_VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "DALAN_AGENT_VERSION is not like 1.250.0: $DALAN_AGENT_VERSION"
  versioned=(-p:Version="$DALAN_AGENT_VERSION" -p:IncludeSourceRevisionInInformationalVersion=false)
fi
dotnet publish "$root/agent/Dalan.Agent/Dalan.Agent.csproj" -c Release -r "$rid" -o "$out" -p:CopyOutputSymbolsToPublishDirectory=false ${versioned[@]+"${versioned[@]}"}

file=dalan; case "$rid" in win-*) file=dalan.exe ;; esac
[ -f "$out/$file" ] || fail "no agent file"
extra=$(ls "$out" | grep -vx "$file" || true)
[ -z "$extra" ] || fail "the agent is more than one file: $extra"

if [ "${3:-}" = --no-run ]; then
  # DEL-21: a file built for another CPU is not run here, so its CPU is checked: Mach-O, ELF or PE of the right machine.
  if command -v file > /dev/null; then
    kind=$(file -b "$out/$file")
    case "$rid" in *-arm64) want='arm64|aarch64|Aarch64' ;; *) want='x86-64|x86_64' ;; esac
    grep -qE "$want" <<< "$kind" || fail "the $rid file is not for its CPU: $kind"
  fi
  # An Apple Silicon Mac runs only a signed file; the linker signs it (ad hoc) also when it is built on an Intel Mac.
  case "$rid" in osx-*) codesign --verify "$out/$file" || fail "the $rid file has no signature" ;; esac
  echo "PASS AGT-01 one native agent file for $rid (not run here)"; exit 0
fi
case "$rid" in
  linux-*) version=$(env -i PATH=/usr/bin:/bin HOME="$HOME" DOTNET_ROOT=/nonexistent "$out/$file" version) ;;
  *) version=$(DOTNET_ROOT=/nonexistent "$out/$file" version) ;;
esac
case "$version" in "dalan "*) ;; *) fail "dalan version said: $version" ;; esac
[ -z "${DALAN_AGENT_VERSION:-}" ] || [ "$version" = "dalan $DALAN_AGENT_VERSION" ] || fail "dalan version said $version, not dalan $DALAN_AGENT_VERSION"
echo "PASS AGT-01 one native agent file for $rid runs ($version)"
