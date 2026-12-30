// Rule: CLI-231
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { runInNewContext } from "node:vm";

function worker() {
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
    return new Response("png", { status: req.url.includes("bad") ? 404 : 200, headers: { "Content-Type": "image/png" } });
  };
  runInNewContext(readFileSync(new URL("../public/sw.js", import.meta.url), "utf8"), { self, URL, caches, fetch, Response });
  function get(path: string) {
    let result: Promise<Response> | undefined;
    listeners.get("fetch")!({ request: new Request(origin + path), respondWith: (p: Promise<Response>) => { result = p; } });
    return result;
  }
  return { calls, get, navigator, saved, origin };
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
