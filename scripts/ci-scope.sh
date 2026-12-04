#!/usr/bin/env bash
# DEL-14: the parts of pr-checks that the changed files need. Reads the changed file names (one a line) on stdin and
# prints web=, server=, agent= (true or false) and tests= (the JSON list of .NET test groups to run, one machine each).
# No file (a run on main itself) runs every part. Usage: git diff --name-only origin/main...HEAD | scripts/ci-scope.sh
set -euo pipefail
web=false server=false agent=false any=false
while IFS= read -r file; do
  [ -n "$file" ] || continue
  any=true
  case "$file" in
    # The always part (Specs and scripts) tests these; the scripts the builds use are Server.
    scripts/publish.sh|scripts/build-release.sh) server=true ;;
    *.md|openspec/*|docs/*|deploy/*|scripts/*|tests/deploy/*|tests/delivery/*|tests/scripts/*|tests/proxy/*) ;;
    .github/workflows/agent-release.yml|.github/agent-systems.json) agent=true ;;
    .github/workflows/pr-checks.yml) web=true server=true agent=true ;;
    .github/*) ;;
    client/*|ui/*|tests/client-e2e/*|VERSION) web=true ;;
    agent/*|tests/console/*) agent=true ;;
    src/*|tests/Dalan.*|tests/Shared/*|tests/Directory.Build.props|Dalan.slnx|global.json|Directory.*|Dockerfile|.dockerignore) server=true ;;
    *) web=true server=true agent=true ;;
  esac
done
$any || { web=true server=true agent=true; }

# Each group is one machine; Identity (about 9 minutes) and Relay (about 7) run alone.
# tests/delivery/ci_workflow_test.sh fails when a test project is in no group.
groups=()
if $server; then
  groups=("Dalan.Identity.Tests" "Dalan.Relay.Tests" "Dalan.Admin.Tests Dalan.Architecture.Tests Dalan.Telegram.Tests"
          "Dalan.Host.Tests" "Dalan.Sites.Tests")
else
  # The server embeds the client; the Sites tests test the agent.
  $web && groups+=("Dalan.Host.Tests")
  $agent && groups+=("Dalan.Sites.Tests")
fi
tests=""; for group in "${groups[@]}"; do tests+="${tests:+,}\"$group\""; done
echo "web=$web"
echo "server=$server"
echo "agent=$agent"
echo "tests=[$tests]"
