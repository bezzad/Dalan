#!/usr/bin/env bash
# Rule: AGT-10
# Rule: AGT-18
# Rule: AGT-41
# The one-line install script picks the agent file for the user's system (fake uname and curl, no network).
set -euo pipefail
script="$(cd "$(dirname "$0")/../.." && pwd)/src/Sites/Dalan.Sites/Downloads/install.sh"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT

# v3: the address of the v3 door as the server writes it (AGT-41), empty while that door is empty.
v3=""
# before: a command that runs in the new home folder before the install.
before=:
# install <system> <cpu>: runs the script as the server serves it; prints the file it downloaded.
install() {
  rm -rf "$tmp/bin" "$tmp/home" && mkdir -p "$tmp/bin" "$tmp/home"
  printf '#!/bin/sh\n[ "$1" = -s ] && echo %s || echo %s\n' "$1" "$2" > "$tmp/bin/uname"
  # The fake curl writes a small agent that answers "dalan version", and records the address.
  cat > "$tmp/bin/curl" <<SH
#!/bin/sh
while [ \$# -gt 1 ]; do [ "\$1" = -o ] && out="\$2"; shift; done
echo "\$1" >> "$tmp/url"
printf '#!/bin/sh\necho dalan 1.0\n' > "\$out"
SH
  chmod +x "$tmp/bin/uname" "$tmp/bin/curl"
  rm -f "$tmp/url"
  (cd "$tmp/home" && eval "$before")
  sed "s|__DALAN_URL__|https://dalan.test|g; s|__DALAN_V3__|$v3|g" "$script" > "$tmp/install.sh"
  HOME="$tmp/home" PATH="$tmp/bin:/usr/bin:/bin" sh "$tmp/install.sh" > "$tmp/out" 2>&1
}

for case in 'Linux x86_64 dalan-linux-x64' 'Linux aarch64 dalan-linux-arm64' 'Darwin arm64 dalan-macos-arm64' 'Darwin x86_64 dalan-macos-x64'; do
  set -- $case
  install "$1" "$2" || fail "install on $1 $2 failed: $(cat "$tmp/out")"
  [ "$(cat "$tmp/url")" = "https://dalan.test/downloads/$3" ] || fail "$1 $2 downloaded $(cat "$tmp/url"), not $3"
  [ -x "$tmp/home/.local/bin/dalan" ] || fail "$1 $2: dalan not installed"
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

# AGT-41: an installed dalan that writes down each run, and says the version given.
has() { echo "mkdir -p .local/bin && printf '#!/bin/sh\necho \"\$*\" >> $tmp/runs\n$1\n' > .local/bin/dalan && chmod +x .local/bin/dalan"; }
door() { [ "$(cat "$tmp/url")" = "https://dalan.test/downloads/$1dalan-linux-x64" ] || fail "$2: downloaded $(cat "$tmp/url")"; }

# While v3 is empty: one download from the old door, and the dalan that is there is not asked.
for before in : "$(has 'echo dalan 2.224.0')" "$(has 'echo dalan 3.0.0')"; do
  rm -f "$tmp/runs"
  install Linux x86_64 || fail "install with an empty v3 door failed: $(cat "$tmp/out")"
  door "" "empty v3 door"
  [ ! -e "$tmp/runs" ] || fail "an empty v3 door asked the installed dalan: $(cat "$tmp/runs")"
done
echo "PASS AGT-41 with the v3 door empty the install does what it did before"

v3=https://dalan.test/downloads/v3
before=:; install Linux x86_64 || fail "a new install with v3 open failed: $(cat "$tmp/out")"
door v3/ "a new computer"
for old in 'echo dalan 2.224.0' 'echo dalan 2.224.0+abc' 'echo dalan 0.9.0' 'exit 1' 'exit 0' 'echo something else'; do
  before=$(has "$old"); install Linux x86_64 || fail "install over '$old' failed: $(cat "$tmp/out")"
  door "" "over '$old'"
done
for new in 'echo dalan 3.0.0' 'echo dalan 3.12.0+abc' 'echo dalan 10.0.0'; do
  before=$(has "$new"); install Linux x86_64 || fail "install over '$new' failed: $(cat "$tmp/out")"
  door v3/ "over '$new'"
done
echo "PASS AGT-41 with v3 open a new computer takes v3, and a dalan older than 3 stays on the old door"

# A dalan that is only on the PATH counts too.
before="printf '#!/bin/sh\necho dalan 2.224.0\n' > ../bin/dalan && chmod +x ../bin/dalan"
install Linux x86_64 || fail "install with dalan on the PATH failed: $(cat "$tmp/out")"
door "" "an old dalan in another folder"
echo "PASS AGT-41 an old dalan in another folder of the PATH stays on the old door"

# install.ps1, run by PowerShell with a fake download. GitHub's Linux machines have pwsh.
if ! command -v pwsh > /dev/null; then
  [ -z "${GITHUB_ACTIONS:-}" ] || fail "no pwsh on this machine: install.ps1 was not run"
  echo "SKIP AGT-41 install.ps1 (no pwsh)"
  exit 0
fi
cat > "$tmp/fake.ps1" <<'PS'
function Invoke-WebRequest {
  param([switch]$UseBasicParsing, [string]$Uri, [string]$OutFile)
  Add-Content -Path $env:URL_LOG -Value $Uri
  Set-Content -Path $OutFile -Value "#!/bin/sh`necho dalan 9.9.9"
  chmod +x $OutFile
}
PS
# windows <v3 address> <command of the installed dalan.exe, or nothing> <door>
windows() {
  rm -rf "$tmp/win" "$tmp/url" "$tmp/runs"; mkdir -p "$tmp/win/dalan"
  if [ -n "$2" ]; then printf '#!/bin/sh\necho "$*" >> %s/runs\n%s\n' "$tmp" "$2" > "$tmp/win/dalan/dalan.exe"; chmod +x "$tmp/win/dalan/dalan.exe"; fi
  { cat "$tmp/fake.ps1"; sed "s|__DALAN_URL__|https://dalan.test|g; s|__DALAN_V3__|$1|g" "${script%.sh}.ps1"; } > "$tmp/install.ps1"
  LOCALAPPDATA="$tmp/win" PROCESSOR_ARCHITECTURE=AMD64 URL_LOG="$tmp/url" pwsh -NoProfile -NonInteractive -File "$tmp/install.ps1" > "$tmp/out" 2>&1 \
    || fail "install.ps1 over '$2' failed: $(cat "$tmp/out")"
  [ "$(cat "$tmp/url")" = "https://dalan.test/downloads/$3dalan-windows-x64.exe" ] || fail "install.ps1 over '$2' downloaded $(cat "$tmp/url")"
  grep -q '^Installed: .*dalan 9.9.9' "$tmp/out" || fail "install.ps1 did not install: $(cat "$tmp/out")"
}
windows "" "" ""
windows "" 'echo dalan 2.224.0' ""
[ ! -e "$tmp/runs" ] || fail "install.ps1 asked the installed dalan with v3 empty"
windows "$v3" "" v3/
windows "$v3" 'echo dalan 2.224.0' ""
windows "$v3" 'exit 1' ""
windows "$v3" 'echo dalan 3.0.0' v3/
echo "PASS AGT-41 install.ps1 chooses the door as install.sh does"
