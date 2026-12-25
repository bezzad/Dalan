#!/usr/bin/env bash
# DEL-24: the console's code in this repository is frozen: it moves to a repository of its own, and a change made only here
# would be lost. Fails when the commits since the base change it. An urgent fix lifts it for its own pull request with a
# line in one of its commit messages: Console-Unfreeze: <why>  (docs/CONSOLE.md, "The freeze").
# Usage: scripts/console-freeze.sh [base, default origin/main]
set -euo pipefail
base="${1:-origin/main}"
frozen=$(git diff --no-renames --name-only "$base...HEAD" |
  grep -E '^(agent/Dalan\.Agent/Console/|agent/Dalan\.Console/|tests/console/)' | grep -v '\.md$' || true)
[ -n "$frozen" ] || { echo "PASS DEL-24 no change of the frozen console code"; exit 0; }
why=$(git log --format=%B "$base..HEAD" | sed -nE 's/^Console-Unfreeze:[[:space:]]*([^[:space:]].*)$/\1/p')
if [ -n "$why" ]; then
  echo "PASS DEL-24 the freeze is lifted for this pull request: $why"
  echo "Bring the same fix to the console's own repository too (docs/CONSOLE.md, The freeze)."
  exit 0
fi
echo "FAIL DEL-24: the console's code is frozen here, and this branch changes it:"
sed 's/^/  /' <<< "$frozen"
echo "Only for an urgent fix: add a line \"Console-Unfreeze: <why>\" to a commit message of the branch (docs/CONSOLE.md, The freeze)."
exit 1
