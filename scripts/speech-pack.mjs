// CLI-216. Run after the client build, before embedding dist in the release.
import { createHash } from "node:crypto";
import { mkdir, readFile, rename, rm, writeFile } from "node:fs/promises";
import { homedir } from "node:os";
import { basename, join } from "node:path";
import { fileURLToPath } from "node:url";
import { files, revision } from "../client/src/speech-pack.ts";

const cache = join(process.env.XDG_CACHE_HOME || join(homedir(), ".cache"), "dalan-speech");
const dist = fileURLToPath(new URL("../client/dist/speech", import.meta.url));
const pack = Object.values(files);
if (process.argv.includes("--compare")) pack.push({ url: "/speech/fa.tzf.gz", size: 35815700,
  v: "aaec798b1752cac92070a21f76ade1eb5773d118990345006f92891978a81514" });

async function bring({ url, size, v }) {
  const name = basename(url), path = join(cache, v);
  const valid = bytes => bytes?.length === size && createHash("sha256").update(bytes).digest("hex") === v;
  const kept = await readFile(path).catch(() => null);
  if (valid(kept)) return kept;
  const folder = name.endsWith(".wasm") ? "web" : "models";
  const source = `https://raw.githubusercontent.com/dkaraush/tinyasr/${revision}/${folder}/${name}`;
  for (let attempt = 1; attempt <= 3; attempt++) {
    try {
      const response = await fetch(source, { redirect: "error", signal: AbortSignal.timeout(180_000) });
      if (!response.ok) throw Error("HTTP " + response.status);
      const bytes = Buffer.alloc(size);
      let offset = 0;
      for await (const chunk of response.body) {
        bytes.set(chunk, offset);
        offset += chunk.length;
      }
      if (offset !== size || !valid(bytes)) throw Error("size or SHA-256 mismatch");
      const temp = path + "." + process.pid;
      try {
        await writeFile(temp, bytes);
        await rename(temp, path);
      } finally { await rm(temp, { force: true }); }
      return bytes;
    } catch (error) {
      console.error(`TinyASR ${name} (attempt ${attempt}/3): ${error.message}`);
    }
  }
  throw Error("Cannot package verified speech files. Release stopped before deployment: " + source);
}

await mkdir(cache, { recursive: true });
await mkdir(dist, { recursive: true });
for (const file of pack) await writeFile(join(dist, basename(file.url)), await bring(file));
