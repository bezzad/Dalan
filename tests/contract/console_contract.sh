#!/usr/bin/env bash
# Rule: DEL-22
# Rule: AGT-38
# Rule: AGT-39
# Rule: CON-468
# The contract between `dalan` and the console (docs/CONSOLE-CONTRACT.md), from outside and with no code of either: the
# test plays `dalan` for the console, then Dalan's server for `dalan`. Linux, macOS and Windows (Git Bash); needs python 3
# and openssl. On macOS and Windows it trusts a certificate for the time of the test, so it runs there only on GitHub.
# Usage: tests/contract/console_contract.sh <dalan> <console>: ... out/dalan out/console, or the one inside it: "out/dalan console"
set -euo pipefail
[ $# = 2 ] || { echo "Usage: $0 <dalan> <console command>"; exit 1; }
python=python3; command -v python3 > /dev/null || python=python
exec "$python" "$(dirname "${BASH_SOURCE[0]}")/console_contract.py" "$1" "$2"
