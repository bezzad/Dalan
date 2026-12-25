#!/usr/bin/env bash
# DEL-14: the parts of pr-checks that the changed files need. Reads the changed file names (one a line) on stdin and
# prints web=, server=, agent= (true or false), build= (true when anything must be built) and tests= (the JSON list of
# .NET test groups to run, one machine each). A change of only a test project runs only that project (DEL-14).
# No file (a run on main itself) runs every part. Usage: git diff --name-only origin/main...HEAD | scripts/ci-scope.sh
set -euo pipefail
web=false server=false agent=false any=false
changed_tests=()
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
    # CLI-191: the examples of the docs run in the Identity tests too.
    client/examples/*) web=true; changed_tests+=(Dalan.Identity.Tests) ;;
    client/*|ui/*|tests/client-e2e/*|VERSION) web=true ;;
    agent/*|tests/console/*|tests/contract/*) agent=true ;;
    # DEL-22: the sites service is the other side of what the contract test checks.
    src/Sites/*) server=true agent=true ;;
    # Relay's test app is also compiled into the Telegram tests.
    tests/Dalan.Relay.Tests/*) changed_tests+=(Dalan.Relay.Tests Dalan.Telegram.Tests) ;;
    tests/Dalan.*.Tests/*) project="${file#tests/}"; changed_tests+=("${project%%/*}") ;;
    src/*|tests/Dalan.*|tests/Shared/*|tests/Directory.Build.props|Dalan.slnx|global.json|Directory.*|Dockerfile|.dockerignore) server=true ;;
    *) web=true server=true agent=true ;;
  esac
done
$any || { web=true server=true agent=true; }

# Each group is one machine; Identity, Relay and Sites take about 2 minutes each, the others seconds.
# tests/delivery/ci_workflow_test.sh fails when a test project is in no group.
all_groups=("Dalan.Identity.Tests" "Dalan.Relay.Tests" "Dalan.Admin.Tests Dalan.Telegram.Tests" "Dalan.Host.Tests"
            "Dalan.Sites.Tests Dalan.Console.Tests Dalan.Architecture.Tests")
groups=()
if $server; then
  groups=("${all_groups[@]}")
else
  # The server embeds the client; the Sites tests test the agent, the Architecture tests its boundary with the console.
  $web && groups+=("Dalan.Host.Tests")
  $agent && groups+=("${all_groups[4]}")
fi
# The group of each changed test project that is not run already.
for project in "${changed_tests[@]}"; do
  for group in "${all_groups[@]}"; do
    case " $group " in *" $project "*) ;; *) continue ;; esac
    case " ${groups[*]} " in *" $group "*) ;; *) groups+=("$group") ;; esac
  done
done
tests=""; for group in "${groups[@]}"; do tests+="${tests:+,}\"$group\""; done
build=false; { $web || $server || $agent || [ -n "$tests" ]; } && build=true
echo "web=$web"
echo "server=$server"
echo "agent=$agent"
echo "build=$build"
echo "tests=[$tests]"
