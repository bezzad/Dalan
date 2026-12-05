#!/usr/bin/env bash
# Rule: AGT-10
# Rule: AGT-18
# Rule: AGT-34
# The one-line install script picks the agent file for the user's system (fake uname and curl, no network).
set -euo pipefail
script="$(cd "$(dirname "$0")/../.." && pwd)/src/Sites/Dalan.Sites/Downloads/install.sh"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT

# install <system> <cpu>: runs the script as the server serves it; prints the file it downloaded.
install() {
  rm -rf "$tmp/bin" "$tmp/home" && mkdir -p "$tmp/bin" "$tmp/home"
  printf '#!/bin/sh\n[ "$1" = -s ] && echo %s || echo %s\n' "$1" "$2" > "$tmp/bin/uname"
  # The fake curl writes a small agent that answers "dalan version", and records the address.
  cat > "$tmp/bin/curl" <<SH
#!/bin/sh
while [ \$# -gt 1 ]; do [ "\$1" = -o ] && out="\$2"; shift; done
echo "\$1" > "$tmp/url"
cat > "\$out" <<'AGENT'
#!/bin/sh
case "\$*" in
  version) echo "dalan 1.0" ;;
  "service restart")
    if [ "\${RESTART_FAIL:-0}" = 1 ]; then
      echo "systemctl could not restart dalan" >&2
      exit 1
    fi
    echo "The Dalan service is not installed: nothing to restart (dalan service install)."
    ;;
  *) exit 99 ;;
esac
AGENT
SH
  chmod +x "$tmp/bin/uname" "$tmp/bin/curl"
  rm -f "$tmp/url"
  sed 's|__DALAN_URL__|https://dalan.test|g' "$script" > "$tmp/install.sh"
  HOME="$tmp/home" PATH="$tmp/bin:/usr/bin:/bin" sh "$tmp/install.sh" > "$tmp/out" 2>&1
}

for case in 'Linux x86_64 dalan-linux-x64' 'Linux aarch64 dalan-linux-arm64' 'Darwin arm64 dalan-macos-arm64' 'Darwin x86_64 dalan-macos-x64'; do
  set -- $case
  install "$1" "$2" || fail "install on $1 $2 failed: $(cat "$tmp/out")"
  [ "$(cat "$tmp/url")" = "https://dalan.test/downloads/$3" ] || fail "$1 $2 downloaded $(cat "$tmp/url"), not $3"
  [ -x "$tmp/home/.local/bin/dalan" ] || fail "$1 $2: dalan not installed"
  grep -q '^dalan service install$' "$tmp/out" || fail "initial service setup must be a separate command"
done
echo "PASS AGT-10 AGT-18 the install script takes the Linux (x64 or ARM64, Raspberry Pi) or the Mac file (Apple or Intel CPU)"

install Linux armv7l && fail "a 32-bit Raspberry Pi system must fail"
grep -q '64-bit Raspberry Pi OS' "$tmp/out" || fail "no clear message for 32-bit: $(cat "$tmp/out")"
[ ! -e "$tmp/url" ] || fail "a 32-bit system downloaded something"
echo "PASS AGT-18 a 32-bit system is told to install the 64-bit one"

install FreeBSD amd64 && fail "an unknown system must fail"
grep -q 'no Dalan agent for FreeBSD amd64' "$tmp/out" || fail "no clear message: $(cat "$tmp/out")"
[ ! -e "$tmp/url" ] && [ ! -e "$tmp/home/.local/bin/dalan" ] || fail "an unknown system downloaded or installed something"
echo "PASS AGT-10 another system gets a clear message and nothing is installed"

RESTART_FAIL=1 install Linux x86_64 && fail "an existing service restart failure must be reported"
[ -x "$tmp/home/.local/bin/dalan" ] || fail "the downloaded executable was lost"
grep -q 'executable is installed, but restarting the existing service failed' "$tmp/out" || fail "service restart failure is hidden"
echo "PASS AGT-34 the executable install and existing service refresh are reported separately"
