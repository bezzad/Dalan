// Rules: CLI-145, OPS-17
// The changelog: made by the build from the code history of main, one entry per main or major release, the version the server shows.
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { existsSync, readFileSync } from "node:fs";
import { test } from "node:test";
import { changelogEntries, changelogHead, isDocsOnly, isFix, publicTitle, versions, type ChangelogEntry, type Commit } from "../src/changelog.ts";
import { readCommits } from "../history.ts";
import { pageFor } from "../src/pages.ts";

const code = ["src/a.cs"];
const docs = ["openspec/changes/m1/tasks.md"];
const commit = (title: string, files: string[], versionFile?: string): Commit =>
  ({ date: "2026-11-20T10:00:00Z", title, files, ...versionFile === undefined ? {} : { versionFile } });

test("OPS-17 a code commit raises major, a docs-only commit raises revision, a new main starts at .0.0", () => {
  const history = [
    commit("First", code),
    commit("Spec", docs),
    commit("Set VERSION", ["VERSION"], "1.1\n"),
    commit("Feature", code),
    commit("Archive", docs),
    commit("README", ["README.md"]),
    commit("Fix", ["client/src/a.ts", "docs/UI.md"]),
    commit("VERSION 1.1 to 1, same main", ["VERSION"], "1"),
    commit("Main 2", ["VERSION", "src/b.cs"], "2"),
    commit("Docs", docs),
  ];
  assert.deepEqual(versions(history), ["v0.1.0", "v0.1.1", "v1.0.0", "v1.1.0", "v1.1.1", "v1.1.2", "v1.2.0", "v1.3.0", "v2.0.0", "v2.0.1"]);
});

test("OPS-17 only openspec/, docs/ and *.md files make a docs-only commit", () => {
  assert.equal(isDocsOnly(["openspec/specs/client/spec.md", "docs/SERVER.md", "README.md", "client/README.md"]), true);
  for (const files of [[], ["VERSION"], ["client/public/llms.txt"], ["docs/SERVER.md", "deploy/version.sh"], [".github/workflows/pr-checks.yml"]])
    assert.equal(isDocsOnly(files), false, files.join(", "));
});

test("CLI-145 the changelog lists only main and major releases, newest first; docs-only revisions are left out", () => {
  const entries = changelogEntries([
    commit("First", code),
    commit("Set VERSION (#5)", ["VERSION"], "1"),
    commit("Next (#6)", code),
    commit("Archive m6 (#7)", docs),
    commit("Last", code),
  ]);
  assert.deepEqual(entries.map(entry => entry.version), ["v1.2.0", "v1.1.0", "v1.0.0", "v0.1.0"]);
  assert.deepEqual(entries.map(entry => entry.title), ["Last", "Next", "Set VERSION", "First"]);
  assert.deepEqual(entries.map(entry => entry.pr), [undefined, 6, 5, undefined]);
});

test("CLI-145 a console release has no entry, and the other versions stay the same", () => {
  const entries = changelogEntries([
    commit("Set VERSION", ["VERSION"], "1"),
    commit("Console: a button (#900)", ["agent/Dalan.Agent/Console/Api.cs", "tests/console/test_dalan_console.py", "tests/client-e2e/a.spec.ts", "docs/CONSOLE.md"]),
    commit("The console program (#901)", ["agent/Dalan.Console/Main.cs", "tests/Dalan.Console.Tests/LauncherTests.cs"]),
    commit("dalan console: the first console (#260)", ["agent/Dalan.Agent/Program.cs"]),
    commit("Console: and the site (#902)", ["agent/Dalan.Agent/Console/Api.cs", "client/src/apps.ts"]),
    commit("Console: and the agent (#903)", ["agent/Dalan.Agent/Console/Api.cs", "agent/Dalan.Agent/Program.cs"]),
    commit("A site test (#904)", ["tests/client-e2e/a.spec.ts"]),
  ]);
  assert.deepEqual(entries.map(entry => [entry.version, entry.pr]), [["v1.6.0", 904], ["v1.5.0", 903], ["v1.4.0", 902], ["v1.0.0", undefined]]);
});

test("CLI-145 in the real history the console releases are gone and the rest keep their versions", t => {
  let commits: ReturnType<typeof readCommits>;
  try { commits = readCommits(new URL("../../", import.meta.url).pathname); } catch { return t.skip("no code history here"); }
  const entries = changelogEntries(commits);
  const version = (pr: number) => entries.find(entry => entry.pr === pr)?.version;
  if (!commits.some(commit => commit.title.endsWith("(#798)"))) return t.skip("the history is not complete here");
  for (const pr of [260, 264, 415, 665, 788, 794, 798]) assert.equal(version(pr), undefined, `#${pr} is listed`);
  assert.deepEqual([262, 275, 276, 790].map(version), ["v1.114.0", "v1.123.0", "v1.124.0", "v1.443.0"]);
});

test("CLI-145 only fix words tag an entry as a fix", () => {
  for (const title of ["Fix bot icon editor: picture blocked by the CSP", "m37: owner's fixes: long press", "Header on top: header taps no longer open the plan card",
    "install.sh keeps symlinks: the server's npm was broken", "Revert the new login", "A bug in the inbox"]) assert.equal(isFix(title), true, title);
  for (const title of ["Each app has its own page", "Send again with a countdown", "Prefix and suffix", "Archive m84 (OPS-26)"]) assert.equal(isFix(title), false, title);
  assert.equal(changelogEntries([commit("Fix the editor (#198)", code)])[0]!.fix, true);
});

test("CLI-145 CLI-41 a title that names Iran says the country instead", () => {
  const [entry] = changelogEntries([commit("Milestone 11: Iran server setup, Iranian users (#17)", code)]);
  assert.equal(entry!.title, "Milestone 11: the country server setup, the country users");
  assert.doesNotMatch(JSON.stringify(entry), /iran/i);
});

test("CLI-145 an old merge commit shows its pull request's title, never the branch", () => {
  const [entry] = changelogEntries([{ ...commit("Merge pull request #9 from bezzad/claude/project-thread-ul6y2y", code),
    body: "Record real client addresses for legal complaints\n\nCo-authored-by: Claude <noreply@anthropic.com>\n" }]);
  assert.equal(entry!.title, "Record real client addresses for legal complaints");
  assert.equal(entry!.pr, 9);
  assert.equal(publicTitle({ title: "Merge pull request #3 from bezzad/docs/design" }), "Pull request (#3)");
});

test("CLI-145 a title never shows a private name", () => {
  assert.equal(publicTitle({ title: "CLAUDE.md: merge after CI passes" }), "project rules: merge after CI passes");
  assert.equal(publicTitle({ title: "Console wording: remove Claude Code from the guide (#275)" }), "Console wording: remove the AI tool from the guide (#275)");
  assert.equal(publicTitle({ title: "Ask Claude, then bezzad" }), "Ask AI, then the owner");
});

test("CLI-145 the head is the version and the time in Tehran, Latin digits", () => {
  const entry: ChangelogEntry = { version: "v1.88.0", date: "2026-11-30T15:56:12Z", title: "x", fix: false };
  assert.equal(changelogHead(entry), "v1.88.0 / 2026-11-30 19:26");
  assert.equal(changelogHead({ ...entry, date: "2026-11-30T19:26:12+03:30" }), "v1.88.0 / 2026-11-30 19:26");
});

test("CLI-145 /changelog is a public page, for a visitor and for a logged-in user", () => {
  for (const loggedIn of [false, true]) assert.equal(pageFor("/changelog", loggedIn), "changelog");
});

test("CLI-145 the build writes changelog.json and leaves it out of the service worker's hash", () => {
  const build = readFileSync(new URL("../build.mjs", import.meta.url), "utf8");
  assert.match(build, /writeFileSync\(path\("dist\/changelog\.json"\)/);
  assert.match(build, /if \(file === "sw\.js" \|\| file === "changelog\.json"\) continue;/);
  const file = new URL("../dist/changelog.json", import.meta.url);
  assert.ok(existsSync(file), "the client is not built: run npm run build");
  const entries = JSON.parse(readFileSync(file, "utf8")) as ChangelogEntry[];
  assert.ok(Array.isArray(entries));
  assert.ok(entries.every(entry => entry.version.endsWith(".0")), "a revision is listed");
  const named = entries.filter(entry => /merge pull request|bezzad|behzad|claude|project-thread/i.test(entry.title));
  assert.deepEqual(named, [], "a title shows a branch or a private name");
});

test("OPS-17 CLI-145 the client counts each of the last commits as deploy/version.sh does", t => {
  const root = new URL("../../", import.meta.url).pathname;
  let commits: ReturnType<typeof readCommits>;
  try { commits = readCommits(root); } catch { return t.skip("no code history here"); }
  const numbers = versions(commits);
  const last = Math.max(0, commits.length - 8);
  for (let i = commits.length - 1; i >= last; i--) {
    const shown = execFileSync("bash", [`${root}deploy/version.sh`, root, commits[i]!.sha], { encoding: "utf8" }).trim();
    assert.equal(numbers[i], shown, `${commits[i]!.sha.slice(0, 7)} ${commits[i]!.title}`);
  }
});
