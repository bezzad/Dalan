// CLI-145: the changelog. The build (build.mjs) makes changelog.json from the git history of main, with no person or AI
// writing it: one entry per main or major release, the same version the server shows (OPS-17), its time and its title.

/**
 * One commit on main, oldest first: the files it changed against its first parent, and `versionFile`, the text of
 * VERSION when this commit changed that file.
 */
export interface Commit { date: string; title: string; files: readonly string[]; versionFile?: string; body?: string }

/** One release in changelog.json, newest first. */
export interface ChangelogEntry { version: string; date: string; title: string; pr?: number; fix: boolean }

/** CLI-145: a title that says a problem was fixed. Only these words count, so the tag is the same on every build. */
export function isFix(title: string): boolean {
  return /\b(fix|fixes|fixed|fixing|bug|bugs|broken|no longer|crash|crashes|revert|reverts|hotfix|regression)\b/i.test(title);
}

/**
 * CLI-145: the title a reader sees. An old merge commit ("Merge pull request #9 from <user>/<branch>") shows the pull
 * request's title (the first line of its body) with "(#9)", never the branch. Private names (the owner's account,
 * the AI helper) never show.
 */
export function publicTitle(commit: Pick<Commit, "title" | "body">): string {
  let title = commit.title;
  const merge = /^Merge pull request #(\d+) from \S+$/.exec(title);
  if (merge) {
    const line = commit.body?.split("\n").map(text => text.trim()).find(Boolean);
    title = `${line || "Pull request"} (#${merge[1]})`;
  }
  return title
    .replace(/\bCLAUDE\.md\b/gi, "project rules")
    .replace(/\bClaude Code\b/gi, "the AI tool")
    .replace(/\bClaude\b/gi, "AI")
    .replace(/\b(bezzad|behzad|khosravifar)\b/gi, "the owner");
}

/** OPS-17: a commit that changes only docs (openspec/, docs/, *.md) is a revision; any other is a major release. */
export function isDocsOnly(files: readonly string[]): boolean {
  return files.length > 0 && files.every(file => /^(openspec|docs)\//.test(file) || file.endsWith(".md"));
}

const consoleCode = /^(agent\/Dalan\.Agent\/Console|agent\/Dalan\.Console|tests\/console|tests\/Dalan\.Console\.Tests)\/.*(?<!\.md)$/;

// CLI-145: the older console releases that isConsoleOnly cannot see, by pull request number: they also changed a few
// shared files. The list is closed: the console now has its own repository and its own list of changes.
const consoleReleases = new Set([260, 264, 269, 315, 333, 337, 373, 395, 423, 464, 649, 665, 788]);

/** CLI-145: a commit that changed the console's code and nothing else but tests and docs. */
export function isConsoleOnly(files: readonly string[]): boolean {
  return files.some(file => consoleCode.test(file))
    && files.every(file => consoleCode.test(file) || /^(tests|openspec|docs)\//.test(file) || file.endsWith(".md"));
}

/**
 * OPS-17: the version of each commit (oldest first), v<main>.<major>.<revision>, as deploy/version.sh gives it. A new
 * main (the first number in VERSION) starts at <main>.0.0; a code commit adds 1 to major and sets revision to 0; a
 * docs-only commit adds 1 to revision. Before any VERSION main is 0.
 */
export function versions(commits: readonly Commit[]): string[] {
  let main = "0", major = 0, revision = 0;
  return commits.map(commit => {
    const next = commit.versionFile?.replace(/\s/g, "").split(".")[0];
    if (next && next !== main) {
      main = next;
      major = 0;
      revision = 0;
    } else if (isDocsOnly(commit.files)) revision++;
    else {
      major++;
      revision = 0;
    }
    return `v${main}.${major}.${revision}`;
  });
}

/**
 * CLI-145: the main and major releases (revision 0), newest first. A docs-only commit has no entry: its change is
 * a revision of the release before it. A console release has no entry either; it still counts in the versions.
 */
export function changelogEntries(commits: readonly Commit[]): ChangelogEntry[] {
  const numbers = versions(commits);
  const entries = commits.flatMap((commit, i) => {
    const version = numbers[i]!;
    if (!version.endsWith(".0")) return [];
    // GitHub adds " (#123)" to a squashed pull request's title.
    const shown = publicTitle(commit);
    const match = /^(.*?)\s*\(#(\d+)\)$/.exec(shown);
    // CLI-41: English text never names the country, so a title that does says "the country" ([I] keeps this file clean too).
    const title = (match ? match[1]! : shown).replace(/[I]ran(ian)?/gi, "the country");
    const entry: ChangelogEntry = { version, date: commit.date, title, fix: isFix(title) };
    if (match) entry.pr = Number(match[2]);
    return isConsoleOnly(commit.files) || consoleReleases.has(entry.pr ?? 0) ? [] : [entry];
  });
  return entries.reverse();
}

/** CLI-145: the head of an entry, `v1.88.0 / 2026-11-30 19:26`, the time in Tehran, Latin digits in both languages. */
export function changelogHead(entry: ChangelogEntry): string {
  const parts = Object.fromEntries(new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Tehran", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hourCycle: "h23",
  }).formatToParts(new Date(entry.date)).map(part => [part.type, part.value]));
  return `${entry.version} / ${parts.year}-${parts.month}-${parts.day} ${parts.hour}:${parts.minute}`;
}
