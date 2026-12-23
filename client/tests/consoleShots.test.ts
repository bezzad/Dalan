// CLI-198: the product pictures of Dalan Console: the list, the files and their sizes agree (docs/CONSOLE-UI.md, "Product pictures").
import assert from "node:assert/strict";
import { readFileSync, readdirSync } from "node:fs";
import { test } from "node:test";
import { shots as inCode, sizes } from "../src/shots.ts";

type Shot = { name: string; device: string; width: number; height: number; en: string; fa: string };
const folder = new URL("../public/console-shots/", import.meta.url);
const shots: Shot[] = JSON.parse(readFileSync(new URL("shots.json", folder), "utf8"));
const names = (shot: Shot) => ["en", "fa"].flatMap(lang => ["light", "dark"].map(theme => `${shot.name}-${lang}-${theme}.webp`));

/** The size a lossy WebP says in its header. */
function sizeOf(file: Buffer): [number, number] {
  assert.equal(file.toString("latin1", 0, 4) + file.toString("latin1", 8, 16), "RIFFWEBPVP8 ");
  return [file.readUInt16LE(26) & 0x3fff, file.readUInt16LE(28) & 0x3fff];
}

test("CLI-198 every product picture is there, in its listed size and small", () => {
  assert.deepEqual(readdirSync(folder).filter(file => file !== "shots.json").sort(), shots.flatMap(names).sort());
  let total = 0;
  for (const shot of shots) for (const name of names(shot)) {
    const file = readFileSync(new URL(name, folder));
    assert.deepEqual(sizeOf(file), [shot.width, shot.height], name);
    assert.ok(file.length < 200_000, `${name} has ${file.length} bytes`);
    total += file.length;
  }
  assert.ok(total < 5_000_000, `${total} bytes in all`);
});

test("CLI-198 every product picture has an alt text in both languages", () => {
  for (const shot of shots) {
    assert.match(shot.fa, /[\u0600-\u06ff]/, shot.name);
    assert.doesNotMatch(shot.en, /[\u0600-\u06ff]|iran/i, shot.name);
    for (const text of [shot.fa, shot.en]) assert.doesNotMatch(text, /VPN|[.۔]$/i, shot.name);
  }
});

test("CLI-198 the list in the code (shots.ts) is the list of the pictures", () => {
  const listed = Object.entries(inCode).map(([name, shot]) => ({ name, device: shot.device, ...sizes[shot.device], en: shot.en, fa: shot.fa }));
  assert.deepEqual(listed, shots);
});
