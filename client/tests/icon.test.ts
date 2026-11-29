// Rule: CLI-50
// The icon editor's frame math, the size fit of a bot icon, and its address. The editor itself runs in a real browser
// (tests/client-e2e/cropper.spec.ts).
import assert from "node:assert/strict";
import { test } from "node:test";
import { clampCrop, drawRect, leastZoom, mostZoom, panBy, startCrop, zoomAt } from "../src/crop.ts";
import { botIconUrl, firstThatFits, hasTransparency, pickIconEncoding, qualities } from "../src/icon.ts";

test("CLI-50 the editor starts on the middle square, as before", () => {
  const wide = { width: 1200, height: 800 };
  // The middle 800 by 800 of 1200 by 800 fills the 512 by 512 icon.
  assert.deepEqual(drawRect(startCrop(wide), wide, 512), { x: -128, y: 0, width: 768, height: 512 });
  const tall = { width: 600, height: 900 };
  assert.deepEqual(drawRect(startCrop(tall), tall, 512), { x: 0, y: -128, width: 512, height: 768 });
  const square = { width: 512, height: 512 };
  assert.deepEqual(drawRect(startCrop(square), square, 512), { x: 0, y: 0, width: 512, height: 512 });
});

test("CLI-50 zooming out leaves a transparent edge, down to half the frame", () => {
  const square = { width: 400, height: 400 };
  const out = zoomAt(startCrop(square), square, 0.8);
  // Zoomed about the middle: the picture stays in the middle with an even edge.
  assert.deepEqual(drawRect(out, square, 512), { x: 51.19999999999999, y: 51.19999999999999, width: 409.6, height: 409.6 });
  assert.equal(zoomAt(out, square, 0.01).zoom, 0.5, "never smaller than half the frame");
  const wide = { width: 1200, height: 800 };
  assert.equal(leastZoom(wide), 1 / 3, "the long side is half the frame");
  assert.equal(zoomAt(startCrop(wide), wide, 100).zoom, mostZoom);
});

test("CLI-50 a moved picture covers the frame when it is bigger, and stays inside it when smaller", () => {
  const square = { width: 400, height: 400 };
  const big = zoomAt(startCrop(square), square, 2);
  assert.deepEqual(panBy(big, square, 5, 5), { zoom: 2, x: 0, y: 0 });
  assert.deepEqual(panBy(big, square, -5, -5), { zoom: 2, x: -1, y: -1 });
  const small = zoomAt(startCrop(square), square, 0.5);
  assert.deepEqual(panBy(small, square, 5, -5), { zoom: 0.5, x: 0.5, y: 0 });
  // A wide picture at zoom 1 moves only from side to side.
  const wide = { width: 1200, height: 800 };
  assert.deepEqual(clampCrop({ zoom: 1, x: -2, y: 0.3 }, wide), { zoom: 1, x: -0.5, y: 0 });
});

test("CLI-50 zooming with two fingers or the wheel keeps the point under them", () => {
  const square = { width: 400, height: 400 };
  const point = { x: 0.25, y: 0.25 };
  const zoomed = zoomAt(startCrop(square), square, 2, point);
  // The picture's point under (0.25, 0.25) is still its quarter point.
  assert.equal((point.x - zoomed.x) / zoomed.zoom, 0.25);
  assert.equal((point.y - zoomed.y) / zoomed.zoom, 0.25);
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
