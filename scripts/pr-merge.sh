#!/usr/bin/env bash
# DEL-17: merges a pull request only when the latest pr-checks run for its head commit finished green.
# A failed, cancelled, missing or unfinished run stops the merge; push a fix and pr-checks runs again by itself (DEL-01).
# Usage: scripts/pr-merge.sh <pull request number>   (DALAN_REPO, default bezzad/Dalan)
set -euo pipefail
pr="${1:?usage: scripts/pr-merge.sh <pull request number>}"
repo="${DALAN_REPO:-bezzad/Dalan}"
fail() { echo "NO MERGE: $*" >&2; exit 1; }

read -r base sha state < <(gh pr view "$pr" -R "$repo" --json baseRefName,headRefOid,state --jq '"\(.baseRefName) \(.headRefOid) \(.state)"')
[ "$state" = OPEN ] || fail "PR $pr is $state"
[ "$base" = main ] || fail "PR $pr targets $base, not main"
run=$(gh run list -R "$repo" --workflow pr-checks.yml --commit "$sha" --limit 1 --json databaseId,status,conclusion \
  --jq '.[0] // empty | "\(.databaseId) \(.status) \(.conclusion)"')
[ -n "$run" ] || fail "no pr-checks run for $sha yet"
read -r id status conclusion <<< "$run"
[ "$status" = completed ] || fail "pr-checks run $id for $sha is $status"
[ "$conclusion" = success ] || fail "pr-checks run $id for $sha ended $conclusion"
echo "pr-checks run $id for $sha is green; merging PR $pr"
# --match-head-commit: a commit pushed after the check is not merged unchecked.
gh pr merge "$pr" -R "$repo" --squash --match-head-commit "$sha"
