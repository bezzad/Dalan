// Rules: CLI-145, OPS-17
// The changelog: made by the build from the code history of main, one entry per release, the version the server shows.
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { existsSync, readFileSync } from "node:fs";
import { test } from "node:test";
import { changelogEntries, changelogHead, isFix, type ChangelogEntry } from "../src/changelog.ts";
import { pageFor } from "../src/pages.ts";

test("CLI-145 the version counts up from the last VERSION change, as deploy/version.sh does; before any VERSION it is v0.0.<n>", () => {
  const entries = changelogEntries([
    { date: "2026-11-20T10:00:00Z", title: "First" },
    { date: "2026-11-21T10:00:00Z", title: "Second" },
    { date: "2026-11-22T10:00:00Z", title: "Set VERSION (#5)", versionFile: "1.1\n" },
    { date: "2026-11-23T10:00:00Z", title: "Next (#6)" },
    { date: "2026-11-24T10:00:00Z", title: "Bigger step", versionFile: "1.2" },
    { date: "2026-11-25T10:00:00Z", title: "Last" },
  ]);
  assert.deepEqual(entries.map(entry => entry.version), ["v1.2.1", "v1.2.0", "v1.1.1", "v1.1.0", "v0.0.2", "v0.0.1"]);
  assert.deepEqual(entries.map(entry => entry.title), ["Last", "Bigger step", "Next", "Set VERSION", "Second", "First"]);
  assert.deepEqual(entries.map(entry => entry.pr), [undefined, undefined, 6, 5, undefined, undefined]);
});

test("CLI-145 only fix words tag an entry as a fix", () => {
  for (const title of ["Fix bot icon editor: picture blocked by the CSP", "m37: owner's fixes: long press", "Header on top: header taps no longer open the plan card",
    "install.sh keeps symlinks: the server's npm was broken", "Revert the new login", "A bug in the inbox"]) assert.equal(isFix(title), true, title);
  for (const title of ["Each app has its own page", "Send again with a countdown", "Prefix and suffix", "Archive m84 (OPS-26)"]) assert.equal(isFix(title), false, title);
  assert.equal(changelogEntries([{ date: "2026-11-30T00:00:00Z", title: "Fix the editor (#198)" }])[0]!.fix, true);
});

test("CLI-145 CLI-41 a title that names Iran says the country instead", () => {
  const [entry] = changelogEntries([{ date: "2026-11-20T10:00:00Z", title: "Milestone 11: Iran server setup, Iranian users (#17)" }]);
  assert.equal(entry!.title, "Milestone 11: the country server setup, the country users");
  assert.doesNotMatch(JSON.stringify(entry), /iran/i);
});

test("CLI-145 the head is the version and the time in Tehran, Latin digits", () => {
  const entry: ChangelogEntry = { version: "v1.1.212", date: "2026-11-30T15:56:12Z", title: "x", fix: false };
  assert.equal(changelogHead(entry), "v1.1.212 / 2026-11-30 19:26");
  assert.equal(changelogHead({ ...entry, date: "2026-11-30T19:26:12+03:30" }), "v1.1.212 / 2026-11-30 19:26");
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
});

test("CLI-145 OPS-17 the newest entry has the version the server shows for this commit", t => {
  const root = new URL("../../", import.meta.url).pathname;
  let head: string;
  try { head = execFileSync("git", ["-C", root, "rev-parse", "HEAD"], { encoding: "utf8", stdio: ["ignore", "pipe", "ignore"] }).trim(); }
  catch { return t.skip("no code history here"); }
  const entries = JSON.parse(readFileSync(new URL("../dist/changelog.json", import.meta.url), "utf8")) as ChangelogEntry[];
  const shown = execFileSync("bash", [`${root}deploy/version.sh`, root, head], { encoding: "utf8" }).trim();
  assert.equal(entries[0]?.version, shown);
});
