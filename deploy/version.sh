#!/usr/bin/env bash
# OPS-17: the shown version of a commit, v<main>.<major>.<revision>, from the first-parent history of main:
#   main      the first number in VERSION (the owner raises it); a new main starts at <main>.0.0; 0 before any VERSION
#   major     +1 for each commit that changes code (anything but docs); the revision goes back to 0
#   revision  +1 for each commit that changes only docs: openspec/, docs/ and *.md files
# client/src/changelog.ts counts the same way for the changelog (CLI-145); a client test keeps them equal.
# DEL-16: with a folder (agent), the folder's own version v<main>.<n>.0: <main> from <folder>/VERSION, <n> the commits of
# main that change a file of the folder that is not .md (a docs-only commit there does not count).
# Usage: deploy/version.sh <git checkout> <commit> [<folder>]
# The commit list goes to awk in the environment: macOS awk refuses a newline in a -v value.
set -euo pipefail
src="$1"
sha="$2"
folder="${3:-}"
file="${folder:+$folder/}VERSION"
# "<commit> <main>" for each commit of main that changed VERSION.
mains=$(git -C "$src" log --first-parent --format=%H "$sha" -- "$file" | while read -r commit; do
  text=$(git -C "$src" show "$commit:$file" 2>/dev/null | tr -d ' \n' || true)
  echo "$commit ${text%%.*}"
done)
git -C "$src" log --reverse --first-parent --diff-merges=first-parent --name-only --format='@@@%H' "$sha" ${folder:+-- "$folder"} |
  MAINS="$mains" FOLDER="$folder" awk '
  BEGIN { folder = ENVIRON["FOLDER"]; n = split(ENVIRON["MAINS"], lines, "\n"); for (i = 1; i <= n; i++) { split(lines[i], part, " "); if (part[2] != "") newMain[part[1]] = part[2] } main = 0 }
  function count() {
    if (commit == "") return
    if ((commit in newMain) && newMain[commit] != main) { main = newMain[commit]; major = 0; revision = 0 }
    else if (files > 0 && docsOnly) { if (folder == "") revision++ }
    else { major++; revision = 0 }
    commit = ""
  }
  /^@@@/ { count(); commit = substr($0, 4); files = 0; docsOnly = 1; next }
  NF { files++; if ((folder != "" || $0 !~ /^(openspec|docs)\//) && $0 !~ /\.md$/) docsOnly = 0 }
  END { count(); printf "v%s.%d.%d\n", main, major, revision }'
