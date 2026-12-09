# m144: automatic PR checks (automation first)

## Why
`pr-checks` ran only by hand (since m99, to save minutes). The owner never wanted that: no routine CI/CD step may need them
or a manual "Run workflow" (owner, 2026-12-05). Agents could not finish a PR without a manual start.

## What changes
- DEL-01: `pr-checks` starts by itself when a pull request to main is opened, reopened or gets a new commit; a newer
  commit cancels the older run of the same PR. Change-based parts (DEL-14) stay, so the cost stays low. "Run workflow"
  stays for recovery only.
- DEL-17: `scripts/pr-merge.sh` merges only when the latest `pr-checks` run of the head commit finished green, pinned to
  that commit; failed, cancelled, skipped, missing or unfinished stops the merge.
- DEL-19 (new): automation first. Every routine workflow starts by itself; only `server-move` runs by hand. The workflow
  test fails on a routine workflow with no automatic trigger, or a doc that asks for a manual `pr-checks` run.
- CLAUDE.md, AGENTS.md, docs/TESTING.md: the permanent rule for all agents.

Other workflows reviewed: `agent-release` and `server-setup` already start after a merge; `ui-test` starts on UI PRs;
`server-move` is an exceptional, by-hand move. No change to releases or deploys.
