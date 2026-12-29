#!/usr/bin/env bash
# Rule: CLI-218
# Rule: CLI-219
# Rule: CLI-220
# Rule: CLI-215
# Rule: CLI-216
# Rule: CLI-217
# Rule: CLI-90
# Rule: SEC-16
# Rule: CLI-81
# Rule: CLI-86
# Rule: CLI-100
# Rule: CLI-101
# Rule: CLI-102
# Rule: CLI-26
# Rule: CLI-50
# Rule: CLI-103
# Rule: CLI-104
# Rule: CLI-105
# Rule: CLI-106
# Rule: CLI-107
# Rule: CLI-109
# Rule: CLI-110
# Rule: CLI-111
# Rule: CLI-112
# Rule: CLI-115
# Rule: CLI-116
# Rule: CLI-135
# Rule: CLI-143
# Rule: CLI-153
# Rule: CLI-157
# Rule: CLI-161
# Rule: CLI-163
# Rule: CLI-164
# Rule: CLI-72
# Rule: CON-30
# Rule: CON-31
# Rule: CON-36
# Rule: CON-38
# Rule: CON-39
# Rule: CON-40
# Rule: CON-41
# Rule: CON-42
# Rule: CON-43
# Rule: CON-44
# Rule: CON-45
# Rule: CON-46
# Rule: CON-49
# Rule: CON-71
# Rule: CON-72
# Rule: CON-73
# Rule: CON-51
# Rule: CON-52
# Rule: CON-60
# Rule: CON-61
# Rule: SITE-55
# Rule: CLI-174
# Rule: CLI-185
# Rule: SITE-56
# Rule: SITE-61
# Rule: SITE-62
# Rule: SITE-75
# Rule: SITE-76
# The browser tests (m32 task 3.2): the built client in Chromium, with the view host on its own origin.
# Needs client/dist (the client step builds it first).
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
[ -f "$root/client/dist/viewer.js" ] || { echo "FAIL: build the client first (client/dist)"; exit 1; }
cd "$root/tests/client-e2e"
npm ci --no-audit --no-fund
# On GitHub the runner also gets the system libraries the browsers need.
npx playwright install ${CI:+--with-deps} --only-shell chromium webkit
# Prepare the same verified pack before both projects start. Transcode only public FLEURS speech.
node ../../scripts/speech-pack.mjs --compare
if [[ -n "${CI:-}" ]] && ! command -v ffmpeg >/dev/null; then sudo apt-get install -y ffmpeg; fi
npx playwright test
echo "PASS CLI-26 CLI-72 CLI-50 CLI-81 CLI-90 CLI-101 CLI-102 CLI-103 CLI-104 CLI-105 CLI-106 CLI-107 CLI-109 CLI-110 CLI-111 CLI-112 CLI-115 CLI-116 CLI-135 CLI-143 CLI-156 CLI-157 CLI-161 CLI-163 CLI-164 SEC-16 CON-30 CON-31 CON-36 CON-38 CON-39 CON-40 CON-41 CON-45 CON-53 the home page, the login card, the dashboard menu, the list pages, the setup flows, the guide layout, the viewers, the icon editor, the chat header, the message box, the own question box and the own domain, the console chat (copy button, project badge, select and delete many sessions) in Chromium"
