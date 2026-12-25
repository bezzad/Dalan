#!/usr/bin/env bash
# Rule: AGT-42
# Rule: AGT-43
# Rule: AGT-44
# Rule: AGT-45
# Rule: DEL-27
# From `dalan` 2.217.0 over the bridge to the console of its own repository and back, from outside and with no code of either.
# The test plays Dalan's server and GitHub. Linux, macOS and Windows (Git Bash); needs python 3 and openssl. On macOS and
# Windows it uses the folders and the trusted certificates of the real user, so it runs there only on GitHub.
# Usage: tests/contract/bridge.sh <dalan 2.217.0> <the bridge> <folder with a console release: manifest.json, manifest.sig and this system's file>
set -euo pipefail
[ $# = 3 ] || { echo "Usage: $0 <dalan 2.217.0> <bridge> <console release folder>"; exit 1; }
python=python3; command -v python3 > /dev/null || python=python
exec "$python" "$(dirname "${BASH_SOURCE[0]}")/bridge.py" "$1" "$2" "$3"
