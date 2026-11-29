// Rule: CLI-50
// The square cut and the size fit of a bot icon, and its address.
import assert from "node:assert/strict";
import { test } from "node:test";
import { botIconUrl, firstThatFits, hasTransparency, pickIconEncoding, qualities, squareCut } from "../src/icon.ts";

test("CLI-50 a wide or tall picture keeps its middle square", () => {
  assert.deepEqual(squareCut(1200, 800), { x: 200, y: 0, size: 800 });
  assert.deepEqual(squareCut(600, 900), { x: 0, y: 150, size: 600 });
  assert.deepEqual(squareCut(512, 512), { x: 0, y: 0, size: 512 });
});

test("CLI-50 the quality falls until the icon fits the limit", async () => {
  const tried: number[] = [];
  // A fake encoder: better quality, bigger file.
  const encode = async (quality: number) => {
    tried.push(quality);
    return new Blob([new Uint8Array(Math.round(quality * 200 * 1024))]);
  };
  const fit = await firstThatFits(encode, 100 * 1024);
  assert.ok(fit && fit.size <= 100 * 1024);
  assert.deepEqual(tried, [0.9, 0.8, 0.7, 0.6, 0.5]);
  assert.equal(await firstThatFits(encode, 10), null);
  assert.equal(tried.length, 5 + qualities.length);
});

test("CLI-50 no icon asks for no image; a new version is a new address", () => {
  assert.equal(botIconUrl(4, 0), null);
  assert.equal(botIconUrl(4, undefined), null);
  assert.equal(botIconUrl(4, 3), "/api/bots/4/icon?v=3");
});

test("CLI-50 a transparent picture is seen", () => {
  assert.equal(hasTransparency(new Uint8ClampedArray([1, 2, 3, 255, 4, 5, 6, 255])), false);
  assert.equal(hasTransparency(new Uint8ClampedArray([1, 2, 3, 255, 0, 0, 0, 0])), true);
});

/** A fake encoder: the sizes of each type, and the calls in order. */
function fakeEncoder(sizes: { png: number; webp: number; jpeg: number; webpType?: string }) {
  const calls: string[] = [];
  const encode = async (type: string, quality?: number) => {
    calls.push(quality === undefined ? type : `${type} ${quality}`);
    const size = type === "image/png" ? sizes.png : Math.round((quality ?? 1) * (type === "image/webp" ? sizes.webp : sizes.jpeg));
    return new Blob([new Uint8Array(size)], { type: type === "image/webp" ? sizes.webpType ?? type : type });
  };
  return { calls, encode };
}

test("CLI-50 a transparent icon stays a PNG when it fits", async () => {
  const { calls, encode } = fakeEncoder({ png: 50_000, webp: 0, jpeg: 0 });
  let flattened = false;
  const icon = await pickIconEncoding(true, encode, () => { flattened = true; }, 100 * 1024);
  assert.equal(icon?.type, "image/png");
  assert.equal(flattened, false);
  assert.deepEqual(calls, ["image/png"]);
});

test("CLI-50 a big transparent icon becomes a WebP, never a JPEG on white", async () => {
  const { encode } = fakeEncoder({ png: 400_000, webp: 150_000, jpeg: 0 });
  let flattened = false;
  const icon = await pickIconEncoding(true, encode, () => { flattened = true; }, 100 * 1024);
  assert.equal(icon?.type, "image/webp");
  assert.ok(icon.size <= 100 * 1024);
  assert.equal(flattened, false);
});

test("CLI-50 a browser that cannot write WebP falls back to a JPEG on white", async () => {
  const { encode } = fakeEncoder({ png: 400_000, webp: 150_000, jpeg: 150_000, webpType: "image/png" });
  let flattened = false;
  const icon = await pickIconEncoding(true, encode, () => { flattened = true; }, 100 * 1024);
  assert.equal(icon?.type, "image/jpeg");
  assert.equal(flattened, true);
});

test("CLI-50 an opaque picture is a JPEG, as before", async () => {
  const { calls, encode } = fakeEncoder({ png: 1, webp: 1, jpeg: 150_000 });
  const icon = await pickIconEncoding(false, encode, () => {}, 100 * 1024);
  assert.equal(icon?.type, "image/jpeg");
  assert.equal(calls[0], "image/jpeg 0.9");
});
