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
download=$(mktemp "$dir/dalan.XXXXXX")
trap 'rm -f "$download"' EXIT
echo "Downloading $file"
curl -fSL --progress-bar -o "$download" "__DALAN_URL__/downloads/$file" \
  || { echo "This server has no agent for $(uname -s) $(uname -m) yet." >&2; exit 1; }
chmod +x "$download"
mv -f "$download" "$dir/dalan"
version=$("$dir/dalan" version)
echo "Installed: $dir/dalan ($version)"
# AGT-31: refresh an existing service. Initial boot setup is a separate command (AGT-34).
if restart=$("$dir/dalan" service restart 2>&1); then
  case "$restart" in
    *"service is not installed"*) echo "Automatic startup is a separate step. After login and a saved site, run:"; echo "dalan service install" ;;
    *) [ -z "$restart" ] || printf '%s\n' "$restart" ;;
  esac
else
  printf '%s\n' "The executable is installed, but restarting the existing service failed." "$restart" >&2
  exit 1
fi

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
