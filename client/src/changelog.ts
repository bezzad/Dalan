// CLI-143: the changelog. The build (build.mjs) makes changelog.json from the git history of main, with no person or AI
// writing it: one entry per commit on main, the same version the server shows (OPS-17), its time and its title.

/** One commit on main, oldest first. `versionFile` is the text of VERSION when this commit changed that file. */
export interface Commit { date: string; title: string; versionFile?: string }

/** One release in changelog.json, newest first. */
export interface ChangelogEntry { version: string; date: string; title: string; pr?: number; fix: boolean }

/** CLI-143: a title that says a problem was fixed. Only these words count, so the tag is the same on every build. */
export function isFix(title: string): boolean {
  return /\b(fix|fixes|fixed|fixing|bug|bugs|broken|no longer|crash|crashes|revert|reverts|hotfix|regression)\b/i.test(title);
}

/**
 * CLI-143, OPS-17: the entries of the commits (oldest first), newest first. The version is v<VERSION>.<commits since VERSION
 * changed>, as deploy/version.sh gives it; before any VERSION it is v0.0.<number of the commit>.
 */
export function changelogEntries(commits: readonly Commit[]): ChangelogEntry[] {
  let base = "";
  let since = 0;
  const entries = commits.map((commit, i) => {
    if (commit.versionFile !== undefined) {
      base = commit.versionFile.replace(/\s/g, "");
      since = 0;
    } else since++;
    const version = base ? `v${base}.${since}` : `v0.0.${i + 1}`;
    // GitHub adds " (#123)" to a squashed pull request's title.
    const match = /^(.*?)\s*\(#(\d+)\)$/.exec(commit.title);
    // CLI-41: English text never names the country, so a title that does says "the country" ([I] keeps this file clean too).
    const title = (match ? match[1]! : commit.title).replace(/[I]ran(ian)?/gi, "the country");
    const entry: ChangelogEntry = { version, date: commit.date, title, fix: isFix(title) };
    if (match) entry.pr = Number(match[2]);
    return entry;
  });
  return entries.reverse();
}

/** CLI-143: the head of an entry, `v1.1.212 / 2026-11-30 19:26`, the time in Tehran, Latin digits in both languages. */
export function changelogHead(entry: ChangelogEntry): string {
  const parts = Object.fromEntries(new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Tehran", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hourCycle: "h23",
  }).formatToParts(new Date(entry.date)).map(part => [part.type, part.value]));
  return `${entry.version} / ${parts.year}-${parts.month}-${parts.day} ${parts.hour}:${parts.minute}`;
}
