#!/usr/bin/env bash
# DEL-14: the parts of pr-checks that the changed files need. Reads the changed file names (one a line) on stdin and prints
#   web=, server=   the site: the client; the server with its release and Docker image
#   agent=          the SDK: `dalan` and `console` with Native AOT, the contract test and the console tests
#   browser=        the browser tests
#   tests=          the JSON list of .NET test groups to compile and run, one machine each
#   build=          true when the build job has anything to do
# No file (a run on main itself) runs every part. Usage: git diff --name-only origin/main...HEAD | scripts/ci-scope.sh
set -euo pipefail
web=false server=false agent=false browser=false any=false
# The .NET test projects of each part. The Sites tests run the agent's code against the real server, so they are the check of
# the tunnel for both sides; the Architecture tests check the boundary between them.
server_tests=(Dalan.Identity.Tests Dalan.Relay.Tests Dalan.Admin.Tests Dalan.Telegram.Tests Dalan.Host.Tests Dalan.Sites.Tests Dalan.Architecture.Tests)
agent_tests=(Dalan.Sites.Tests Dalan.Console.Tests Dalan.Architecture.Tests)
tests=()
web() { web=true browser=true; tests+=(Dalan.Host.Tests); } # the server embeds the client
server() { server=true browser=true; tests+=("${server_tests[@]}"); }
agent() { agent=true; tests+=("${agent_tests[@]}"); }
while IFS= read -r file; do
  [ -n "$file" ] || continue
  any=true
  case "$file" in
    # Shared by the site and the SDK, or the checks themselves.
    global.json|Directory.*) server; agent ;;
    .github/workflows/pr-checks.yml|scripts/ci-scope.sh) web; server; agent ;;
    # The always part (Specs and scripts) tests these, but not the scripts that another part uses.
    scripts/publish.sh|scripts/build-release.sh|tests/delivery/release_smoke_test.sh) server ;;
    scripts/sign-agent.sh) tests+=(Dalan.Sites.Tests) ;;
    tests/delivery/agent_smoke_test.sh|tests/delivery/console_smoke_test.sh) agent=true ;;
    *.md|openspec/*|docs/*|deploy/*|scripts/*|tests/deploy/*|tests/delivery/*|tests/scripts/*|tests/proxy/*) ;;
    .github/workflows/agent-release.yml|.github/agent-systems.json) agent=true ;;
    .github/*) ;;
    # The site.
    # CLI-191: the examples of the docs run in the Identity tests too.
    client/examples/*) web; tests+=(Dalan.Identity.Tests) ;;
    # The gate pages of the sites service embed the design tokens; the console has its own copy.
    ui/*) web; tests+=(Dalan.Sites.Tests) ;;
    client/*|VERSION) web ;;
    src/*|Dalan.slnx|Dockerfile|.dockerignore) server ;;
    tests/client-e2e/*) browser=true ;;
    # The SDK. The browser tests also open the console's page. bridge-test runs the bridge's own files (DEL-27).
    agent/Dalan.Agent/Console/web/*|agent/Dalan.Agent/Console/ui/*) agent; browser=true ;;
    agent/*) agent ;;
    tests/contract/bridge.*) ;;
    tests/console/*|tests/contract/*) agent=true ;;
    # The .NET tests. Relay's test app is also compiled into the Telegram tests.
    tests/Dalan.Relay.Tests/*) tests+=(Dalan.Relay.Tests Dalan.Telegram.Tests) ;;
    tests/Dalan.*.Tests/*) project="${file#tests/}"; tests+=("${project%%/*}") ;;
    tests/Shared/*|tests/Directory.Build.props|tests/.editorconfig) tests+=("${server_tests[@]}" "${agent_tests[@]}") ;;
    *) web; server; agent ;;
  esac
done
$any || { web; server; agent; }

# Each group is one machine; Identity, Relay and Sites take about 2 minutes each, the others seconds.
# tests/delivery/ci_workflow_test.sh fails when a test project is in no group.
groups=("Dalan.Identity.Tests" "Dalan.Relay.Tests" "Dalan.Admin.Tests Dalan.Telegram.Tests" "Dalan.Host.Tests"
        "Dalan.Sites.Tests Dalan.Console.Tests Dalan.Architecture.Tests")
json=""
for group in "${groups[@]}"; do
  needed=""
  for project in $group; do
    case " ${tests[*]} " in *" $project "*) needed+="${needed:+ }$project" ;; esac
  done
  [ -z "$needed" ] || json+="${json:+,}\"$needed\""
done
build=false; { $web || $server || [ -n "$json" ]; } && build=true
echo "web=$web"
echo "server=$server"
echo "agent=$agent"
echo "browser=$browser"
echo "build=$build"
echo "tests=[$json]"
