#!/usr/bin/env bash
# Rule: DEL-24
# scripts/console-freeze.sh in a small repository of its own, and its place in pr-checks.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
fail() { echo "FAIL: $*"; exit 1; }
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
mkdir "$tmp/repo"; cd "$tmp/repo"; out="$tmp/out.txt"
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null GIT_AUTHOR_NAME=t GIT_AUTHOR_EMAIL=t@t GIT_COMMITTER_NAME=t GIT_COMMITTER_EMAIL=t@t
git init -q -b main .
put() { mkdir -p "$(dirname "$1")"; echo "$RANDOM$RANDOM" >> "$1"; git add -A; }
put agent/Dalan.Agent/Console/Chat.cs; put agent/Dalan.Agent/Launcher.cs; git commit -qm start
# try <expected: pass|fail> <commit message> <file>...: a branch of main with one commit
try() {
  local want="$1" message="$2" got=pass; shift 2
  git checkout -q -B work main
  for file in "$@"; do put "$file"; done
  git commit -qm "$message"
  bash "$root/scripts/console-freeze.sh" main > "$out" || got=fail
  [ "$got" = "$want" ] || fail "$got, not $want, for \"$message\" ($*): $(cat "$out")"
}
try pass "agent" agent/Dalan.Agent/Launcher.cs tests/contract/console_contract.py docs/CONSOLE.md
try pass "docs of the console" agent/Dalan.Agent/Console/README.md tests/console/CHECKLIST.md
for file in agent/Dalan.Agent/Console/Chat.cs agent/Dalan.Agent/Console/web/new.js agent/Dalan.Agent/Console/ui/tokens.css agent/Dalan.Console/Launcher.cs tests/console/test_dalan_console.py; do
  try fail "a change" "$file"
  grep -qF "  $file" "$out" || fail "the file is not named: $(cat "$out")"
  grep -qF 'Console-Unfreeze: <why>' "$out" || fail "it does not say how to lift the freeze"
done
try fail $'a change\n\nConsole-Unfreeze:' agent/Dalan.Agent/Console/Chat.cs
try fail $'a change\n\nConsole-Unfreeze:   ' agent/Dalan.Agent/Console/Chat.cs
try fail "a change that talks of Console-Unfreeze: here" agent/Dalan.Agent/Console/Chat.cs
try pass $'a fix\n\nConsole-Unfreeze: the terminal does not open' agent/Dalan.Agent/Console/Chat.cs
grep -qF 'the terminal does not open' "$out" || fail "the reason is not shown"
# A file that moves out or goes is a change too.
git checkout -q -B work main; git mv agent/Dalan.Agent/Console/Chat.cs agent/Dalan.Agent/Chat.cs; git commit -qm move
bash "$root/scripts/console-freeze.sh" main > "$out" && fail "a frozen file moved away unseen"
# The line of an earlier pull request, now on main, lifts nothing.
git checkout -q main; git commit -q --allow-empty -m $'old\n\nConsole-Unfreeze: before'
try fail "a change" agent/Dalan.Agent/Console/Chat.cs
# pr-checks runs it in the job every other one waits for, with the whole history.
job=$(awk '/^  scope:/ { on = 1; next } on && /^  [a-z]/ { exit } on' "$root/.github/workflows/pr-checks.yml")
grep -qF 'bash scripts/console-freeze.sh' <<< "$job" || fail "pr-checks does not run the freeze check"
grep -qF 'fetch-depth: 0' <<< "$job" || fail "the freeze check does not see the commits"
echo "PASS DEL-24 the console's code is frozen, and one line lifts it"
