#!/bin/sh
# Installs the Dalan agent (AGT-10). Run: curl -fsSL __DALAN_URL__/install.sh | sh
# Puts one file, "dalan", in ~/.local/bin (or $DALAN_INSTALL). Needs no root and no .NET.
set -eu

case "$(uname -s)-$(uname -m)" in
  Linux-x86_64 | Linux-amd64) file=dalan-linux-x64 ;;
  # AGT-18: Raspberry Pi with a 64-bit system (Pi 3, 4, 5, Zero 2) and other ARM64 boards.
  Linux-aarch64 | Linux-arm64) file=dalan-linux-arm64 ;;
  Linux-armv7l | Linux-armv6l) echo "Your system is 32-bit. Install the 64-bit Raspberry Pi OS (or another 64-bit Linux) to run the Dalan agent." >&2; exit 1 ;;
  Darwin-arm64) file=dalan-macos-arm64 ;;
  Darwin-x86_64) file=dalan-macos-x64 ;;
  *) echo "Sorry, there is no Dalan agent for $(uname -s) $(uname -m) yet." >&2; exit 1 ;;
esac

dir="${DALAN_INSTALL:-$HOME/.local/bin}"
mkdir -p "$dir"
url="__DALAN_URL__/downloads/$file"
# AGT-41: the address for dalan 3 and newer, empty while there is none. A dalan older than 3 (or one that does not say its
# version) first gets the last full version above, which moves its console before the next step.
v3="__DALAN_V3__"
if [ -n "$v3" ]; then
  installed=$(command -v "$dir/dalan" || command -v dalan || true)
  version=new
  [ -z "$installed" ] || version=$("$installed" version 2>/dev/null </dev/null) || version=old
  case "$version" in
    new | "dalan "[3-9].* | "dalan "[1-9][0-9]*.*) url="$v3/$file" ;;
  esac
fi
echo "Downloading $file"
curl -fSL --progress-bar -o "$dir/dalan.new" "$url" \
  || { rm -f "$dir/dalan.new"; echo "This server has no agent for $(uname -s) $(uname -m) yet." >&2; exit 1; }
chmod +x "$dir/dalan.new"
mv -f "$dir/dalan.new" "$dir/dalan"
echo "Installed: $dir/dalan ($("$dir/dalan" version))"
# AGT-31: a service that runs already is started again, so the new version runs now (it says so when none is installed)
"$dir/dalan" service restart 2>/dev/null | grep -v "not installed" || true

case ":$PATH:" in
  *":$dir:"*) ;;
  *)
    for profile in "$HOME/.bashrc" "$HOME/.zshrc" "$HOME/.profile"; do
      [ -f "$profile" ] || continue
      grep -qs "$dir" "$profile" || printf '\nexport PATH="%s:$PATH"\n' "$dir" >> "$profile"
    done
    echo "Open a new terminal (or run: export PATH=\"$dir:\$PATH\") so the command dalan is found."
    ;;
esac
echo "Next: the login command from the My apps page."
