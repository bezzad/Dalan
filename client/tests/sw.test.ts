// Rule: CLI-231
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { runInNewContext } from "node:vm";

function worker(status = 200) {
  const origin = "https://dalanet.ir";
  const navigator = { onLine: true };
  const saved = new Map<string, Response>();
  const calls: string[] = [];
  const listeners = new Map<string, (event: unknown) => void>();
  const self = { location: { origin }, navigator,
    addEventListener: (name: string, handler: (event: unknown) => void) => listeners.set(name, handler) };
  const caches = { open: async (name: string) => ({
    match: async (req: Request) => saved.get(name + req.url)?.clone(),
    put: async (req: Request, response: Response) => saved.set(name + req.url, response),
  }) };
  const fetch = async (req: Request) => {
    calls.push(req.url);
    return new Response("png", { status: req.url.includes("bad") ? 404 : status, headers: { "Retry-After": "3", "Content-Type": "image/png" } });
  };
  const waits: number[] = [];
  const setTimeout = (fn: () => void, ms: number) => { waits.push(ms); fn(); };
  runInNewContext(readFileSync(new URL("../public/sw.js", import.meta.url), "utf8"), { self, URL, caches, fetch, Response, setTimeout });
  function get(path: string) {
    let result: Promise<Response> | undefined;
    listeners.get("fetch")!({ request: new Request(origin + path), respondWith: (p: Promise<Response>) => { result = p; } });
    return result;
  }
  return { calls, waits, get, navigator, saved, origin };
}

test("CLI-231 immutable PNGs use a separate cache first, online and offline, never cache API or errors", async () => {
  const { calls, get, navigator, saved, origin } = worker();
  const url = "/button-icons/4/abcdefghijklmnopqrstuv.png";
  assert.equal(get("/api/bots/4/button-icons"), undefined);
  assert.equal((await get(url))?.status, 200);
  assert.deepEqual([...saved.keys()], ["dalan-button-icons" + origin + url]);
  assert.equal(await (await get(url))?.text(), "png");
  navigator.onLine = false;
  assert.equal(await (await get(url))?.text(), "png");
  assert.deepEqual(calls, [origin + url]);
  navigator.onLine = true;
  assert.equal((await get(url.replace("abc", "bad")))?.status, 404);
  assert.equal(saved.size, 1);
});

test("CLI-231 concurrent buttons share the same request and get independent bodies", async () => {
  const { get, calls } = worker();
  const buttons = await Promise.all(Array.from({ length: 30 }, () => get("/button-icons/4/abcdefghijklmnopqrstuv.png")));
  assert.equal(calls.length, 1);
  assert.deepEqual(await Promise.all(buttons.map(b => b!.text())), Array(30).fill("png"));
});

test("CLI-231 wait Retry-After once, leave a repeated 429 out of storage", async () => {
  const { get, calls, saved, waits } = worker(429);
  assert.equal((await get("/button-icons/4/abcdefghijklmnopqrstuv.png"))?.status, 429);
  assert.equal(calls.length, 2);
  assert.deepEqual(waits, [3000]);
  assert.equal(saved.size, 0);
});
