// Builds the PWA into client/dist: compiled scripts, the files of client/public, and the font.
// Plain Node, so it runs the same on Linux, macOS and Windows. The server embeds client/dist (CLI-02).
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { cpSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { changelogEntries } from "./src/changelog.ts";
import { heads } from "./src/heads.ts";
import { examplesAddress, exampleTabs } from "./src/loginDocs.ts";
import { readCommits } from "./history.ts";

const root = fileURLToPath(new URL(".", import.meta.url));
const path = (...parts) => root + parts.join("/");

rmSync(path("dist"), { recursive: true, force: true });
execFileSync(process.execPath, [path("node_modules/typescript/bin/tsc"), "-p", path("tsconfig.build.json")], { stdio: "inherit" });
cpSync(path("public"), path("dist"), { recursive: true });
for (const file of ["tokens.css", "controls.css", "not-found.css"]) cpSync(path("../ui", file), path("dist", file));

// CLI-220. Keep the licence and external documentation references in the notice (CLI-03).
// The pinned browser module is loaded only when the user requests a transcript.
const media = path("node_modules/mediabunny");
const bundle = readFileSync(media + "/dist/bundles/mediabunny.min.mjs", "utf8");
const { version } = JSON.parse(readFileSync(media + "/package.json", "utf8"));
const references = [];
const local = bundle.replace(/https:\/\/[^ '"\n]+\//g, address => {
  references.push(address);
  return "/speech/mediabunny.txt";
});
writeFileSync(path("dist/speech/mediabunny.js"), local);
writeFileSync(path("dist/speech/mediabunny.txt"), [
  "Mediabunny " + version + " by Vanilagy and contributors. Source (including src/):",
  "https://registry.npmjs.org/mediabunny/-/mediabunny-" + version + ".tgz",
  "Dalan moves documentation addresses from the prebuilt module to this file, in order:",
  ...references, readFileSync(media + "/LICENSE", "utf8"),
].join("\n"));

// CLI-191: use only the files in the guide. Build output and local settings never go into the samples.
mkdirSync(path("dist/examples"), { recursive: true });
const examples = Object.fromEntries(exampleTabs.map(({ file }) =>
  [file, readFileSync(path("examples/sign-in-with-dalan", file), "utf8")]));
writeFileSync(path("dist" + examplesAddress), JSON.stringify(examples));

// CLI-203: the Persian title, description and picture of each public page, for the host (src/Dalan.Host/PageHeads.cs).
writeFileSync(path("dist/heads.json"), JSON.stringify(Object.fromEntries(
  Object.entries(heads).map(([address, { fa, image }]) => [address, { ...fa, ...(image ? { image } : {}) }]))));

// The fonts come from npm packages and is served by us, never by a foreign host (CLAUDE.md rule 7).
mkdirSync(path("dist/fonts"), { recursive: true });
cpSync(path("node_modules/vazirmatn/fonts/webfonts/Vazirmatn[wght].woff2"), path("dist/fonts/vazirmatn.woff2"));
cpSync(path("node_modules/vazirmatn/OFL.txt"), path("dist/fonts/OFL.txt"));
// Inter for Latin letters (owner, 2026-11-20: Vazirmatn's Latin looked poor); Vazirmatn draws everything else.
cpSync(path("node_modules/@fontsource-variable/inter/files/inter-latin-wght-normal.woff2"), path("dist/fonts/inter.woff2"));
cpSync(path("node_modules/@fontsource-variable/inter/LICENSE"), path("dist/fonts/OFL-Inter.txt"));
// CLI-103: the display font of the home page's big titles: Source Serif 4 for Latin letters, Noto Naskh Arabic for Persian.
cpSync(path("node_modules/@fontsource-variable/source-serif-4/files/source-serif-4-latin-wght-normal.woff2"), path("dist/fonts/serif.woff2"));
cpSync(path("node_modules/@fontsource-variable/source-serif-4/LICENSE"), path("dist/fonts/OFL-SourceSerif4.txt"));
cpSync(path("node_modules/@fontsource-variable/noto-naskh-arabic/files/noto-naskh-arabic-arabic-wght-normal.woff2"), path("dist/fonts/naskh.woff2"));
cpSync(path("node_modules/@fontsource-variable/noto-naskh-arabic/LICENSE"), path("dist/fonts/OFL-NotoNaskhArabic.txt"));

// CLI-145: the changelog, from the git history of main (first parent: one commit per pull request); only main and
// major releases, no docs-only revisions (OPS-17). No git (a copy without .git): an empty list, and the page says so.
let commits = [];
try { commits = readCommits(path("..")); } catch { console.warn("No git history: changelog.json is empty"); }
writeFileSync(path("dist/changelog.json"), JSON.stringify(changelogEntries(commits)));

// CLI-124: a hash of every built file goes into sw.js, so a new release is a new service worker and open apps reload.
// The same client gives the same hash, so a server-only release reloads nobody. changelog.json changes with every
// commit (CLI-145), so it is left out.
const hash = createHash("sha256");
for (const file of readdirSync(path("dist"), { recursive: true, encoding: "utf8" }).sort()) {
  if (file === "sw.js" || file === "changelog.json") continue;
  try { hash.update(file).update(readFileSync(path("dist", file))); } catch { /* a folder */ }
}
// CLI-221: only modules imported by the app belong to the offline shell.
const modules = new Set(["/main.js"]);
for (const name of modules) {
  const script = readFileSync(path("dist" + name), "utf8");
  for (const match of script.matchAll(/(?:from |^import )["'](\.[^"']+\.js)["']/gm)) {
    modules.add(new URL(match[1], "https://localhost" + name).pathname);
  }
}
const worker = path("dist/sw.js");
writeFileSync(worker, readFileSync(worker, "utf8")
  .replace("__BUILD__", hash.digest("hex").slice(0, 16))
  .replace('"__MODULES__"', JSON.stringify([...modules]).slice(1, -1)));
