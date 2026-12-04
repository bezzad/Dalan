// CLI-145, OPS-17: the commits of main (first parent), oldest first, for the changelog: sha, time, title, the files each
// changed against its first parent, the body of an old merge commit (as deploy/version.sh reads them), and the text of VERSION where it changed.
// Runs in Node at build time only (build.mjs); it is not part of the built client. Throws without git history.
import { execFileSync } from "node:child_process";
import type { Commit } from "./src/changelog.ts";

export function readCommits(root: string, ref = "HEAD"): (Commit & { sha: string })[] {
  const git = (...args: string[]) => execFileSync("git", ["-C", root, ...args], { encoding: "utf8", stdio: ["ignore", "pipe", "ignore"], maxBuffer: 64 << 20 });
  const changed = new Set(git("log", "--first-parent", "--format=%H", ref, "--", "VERSION").split("\n").filter(Boolean));
  const log = git("log", "--first-parent", "--reverse", "--diff-merges=first-parent", "--name-only", "--format=%x1e%H%x1f%cI%x1f%s", ref);
  return log.split("\x1e").filter(Boolean).map(block => {
    const [head = "", ...files] = block.split("\n").filter(Boolean);
    const [sha = "", date = "", title = ""] = head.split("\x1f");
    // An old merge commit names a branch; its body holds the pull request's title (publicTitle).
    const body = title.startsWith("Merge pull request #") ? git("log", "-1", "--format=%b", sha) : undefined;
    const commit = { sha, date, title, files, ...body === undefined ? {} : { body } };
    if (!changed.has(sha)) return commit;
    let versionFile = "";
    try { versionFile = git("show", `${sha}:VERSION`); } catch { /* VERSION was deleted */ }
    return { ...commit, versionFile };
  });
}
