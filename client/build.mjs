// Builds the PWA into client/dist: compiled scripts, the files of client/public, and the font.
// Plain Node, so it runs the same on Linux, macOS and Windows. The server embeds client/dist (CLI-02).
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { cpSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL(".", import.meta.url));
const path = (...parts) => root + parts.join("/");

rmSync(path("dist"), { recursive: true, force: true });
execFileSync(process.execPath, [path("node_modules/typescript/bin/tsc"), "-p", path("tsconfig.build.json")], { stdio: "inherit" });
cpSync(path("public"), path("dist"), { recursive: true });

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

// CLI-124: a hash of every built file goes into sw.js, so a new release is a new service worker and open apps reload.
// The same client gives the same hash, so a server-only release reloads nobody.
const hash = createHash("sha256");
for (const file of readdirSync(path("dist"), { recursive: true, encoding: "utf8" }).sort()) {
  if (file === "sw.js") continue;
  try { hash.update(file).update(readFileSync(path("dist", file))); } catch { /* a folder */ }
}
const worker = path("dist/sw.js");
writeFileSync(worker, readFileSync(worker, "utf8").replace("__BUILD__", hash.digest("hex").slice(0, 16)));
