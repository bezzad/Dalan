// Rule: CLI-216
// Rule: CLI-217
import { expect, test } from "@playwright/test";
import { readFileSync } from "node:fs";

const fa = "بزرگترین مسابقه سال در ماه دسامبر در زمین‌های چوگان «لاس کانیتاس» اتفاق می‌افتد.";
const en = "When you call someone who is thousands of miles away, you are using a satellite.";
function wer(reference: string, actual: string) {
  const tokens = (s: string) => s.toLowerCase().replace(/\u200c/g, "").match(/[\p{L}\p{N}]+/gu) ?? [];
  const wanted = tokens(reference);
  let cost = Array.from({ length: wanted.length + 1 }, (_, i) => i);
  for (const word of tokens(actual)) {
    const next = [cost[0] + 1];
    wanted.forEach((v, i) => next.push(Math.min(next[i] + 1, cost[i + 1] + 1, cost[i] + Number(v !== word))));
    cost = next;
  }
  return Math.round(1000 * cost.at(-1)! / wanted.length) / 10;
}

test.use({ serviceWorkers: "block" });
test("CLI-216 CLI-217 real streaming TinyASR, cache integrity, two languages and sustained throughput", async ({ page, request }) => {
  test.setTimeout(240_000);
  const worker = await request.get("/speech-worker.js");
  expect(worker.status()).toBe(200);
  expect(worker.headers()["content-security-policy"]).toContain("wasm-unsafe-eval");
  const requests: string[] = [];
  page.on("request", r => { if (r.url().includes("/speech/")) requests.push(r.url()); });
  for (const name of ["fa_ir", "en_us"]) await page.route("**/" + name + ".wav", route =>
    route.fulfill({ contentType: "audio/wav", body: readFileSync("fixtures/speech/" + name + ".wav") }));
  await page.goto("/@mofidbot");
  await expect(page.locator("form.compose")).toBeVisible();
  expect(requests).toEqual([]);

  const results = await page.evaluate(async () => {
    const { Speech } = await import("/speech.js");
    const ctx = new OfflineAudioContext(1, 16000, 16000);
    const decode = async (name: string) => (await ctx.decodeAudioData(await (await fetch("/" + name + ".wav")).arrayBuffer())).getChannelData(0);
    const fa = await decode("fa_ir"), en = await decode("en_us");
    const mixed = new Float32Array(fa.length + 8000 + en.length);
    mixed.set(fa); mixed.set(en, fa.length + 8000);
    const results = [];
    // Only the test substitutes the Persian-only pack. Use the same worker and session API in both cases.
    const post = Worker.prototype.postMessage;
    let mono = true;
    Worker.prototype.postMessage = function (message, ...args: any[]) {
      if (message.t === "load" && mono) message.files.model = { url: "/speech/fa.tzf.gz", size: 35815700,
        v: "aaec798b1752cac92070a21f76ade1eb5773d118990345006f92891978a81514" };
      return Reflect.apply(post, this, [message, ...args]);
    };
    for (const model of ["fa", "en-fa"]) {
      mono = model === "fa";
      const engine = new Speech({ packMb: 40, loadSeconds: 90, waitSeconds: 10 });
      await engine.load(() => {});
      async function run(clip: string, pcm: Float32Array, lang: string, repeat = 1) {
        const times: number[] = [], peakLag: number[] = [];
        let lag = 0;
        let text = "", first = 0, audio = 0, worst = 0, failure = "";
        const session = engine.start(lang, (event: any) => {
          if (event.type === "partial" && (event.open.length || event.tail.length) && !first) first = audio;
          if (event.type === "commit") text += event.words.map((word: any) => (word.join ? "" : " ") + word.text).join("");
        }, (reason: Error) => { failure = reason.message; });
        for (let i = 0; i < repeat; i++) {
          const begin = performance.now();
          let peak = 0;
          for (let j = 0; j < pcm.length; j += 640) {
            const piece = pcm.slice(j, j + 640);
            const duration = piece.length / 16;
            audio += duration;
            const start = performance.now();
            await session.push(piece);
            const cost = performance.now() - start;
            worst = Math.max(worst, cost);
            // Backlog with packets arriving every 40 ms, carrying excess work into the next utterance.
            lag = Math.max(0, lag - duration) + cost;
            peak = Math.max(peak, lag);
          }
          times.push(Math.round(performance.now() - begin));
          peakLag.push(Math.round(peak));
        }
        await session.finish();
        if (failure) throw Error(failure);
        return { model, clip, lang, first: Math.round(first), text, audio: Math.round(audio), times, peakLag, worst: Math.round(worst) };
      }
      results.push(await run("fa", fa, "fa"), await run("en", en, mono ? "fa" : "en"), await run("mixed", mixed, "fa"));
      if (!mono) results.push(await run("mixed", mixed, "en"), await run("long", en, "en", 16));
      engine.close();
    }
    return results;
  });
  for (const result of results) {
    const { text, ...timing } = result;
    console.log("CLI-217", JSON.stringify({ ...timing, wer: result.clip === "long" ? undefined :
      wer(result.clip === "fa" ? fa : result.clip === "en" ? en : fa + " " + en, text) }));
  }
  for (const result of results.filter(r => r.model === "en-fa" && ["en", "fa"].includes(r.clip))) {
    expect(result.first).toBeGreaterThan(0);
    expect(result.first).toBeLessThan(result.audio);
    expect(wer(result.clip === "fa" ? fa : en, result.text)).toBeLessThan(55);
  }
  const long = results.at(-1)!;
  expect(long.times.length).toBe(16);
  expect(Math.max(...long.peakLag)).toBeLessThan(2000);
  expect(Math.max(...long.times)).toBeLessThan(long.audio / 16);
  expect(requests).toHaveLength(4); // one engine, VAD and two models
  const files = await page.evaluate(async () => {
    const open = indexedDB.open("dalan-speech");
    return new Promise<number>((resolve, reject) => {
      open.onsuccess = () => {
        const tx = open.result.transaction("files", "readwrite");
        const store = tx.objectStore("files"), count = store.count();
        store.put(new ArrayBuffer(30111631), "model");
        tx.oncomplete = () => { open.result.close(); resolve(count.result); };
        tx.onabort = () => reject(tx.error);
      };
    });
  });
  expect(files).toBe(3);
  // CLI-222: time to ready with a new worker from the kept files (every chat change before) and with the loaded one.
  const ready = await page.evaluate(async () => {
    const { Speech } = await import("/speech.js");
    const engine = new Speech({ packMb: 40, loadSeconds: 90, waitSeconds: 10 });
    const time = async () => {
      const from = performance.now();
      await engine.load(() => {});
      return Math.round((performance.now() - from) * 10) / 10;
    };
    const fresh = await time(), loaded = await time();
    engine.close();
    return { fresh, loaded };
  });
  console.log("CLI-222 ready ms", JSON.stringify(ready));
  expect(requests).toHaveLength(5);
  expect(requests.at(-1)).toContain("/speech/en-fa.tzf.gz");
});

test("CLI-217 the real worklet captures 40 ms pieces of 16 kHz audio", async ({ page }) => {
  await page.goto("/@mofidbot");
  const sizes = await page.evaluate(async () => {
    const context = new OfflineAudioContext(1, 48000, 48000);
    await context.audioWorklet.addModule("/speech-mic.js");
    const node = new AudioWorkletNode(context, "speech-mic");
    const source = context.createOscillator();
    source.connect(node);
    node.connect(context.destination);
    const pieces: number[] = [];
    const got = new Promise<void>(resolve => {
      node.port.onmessage = ({ data }) => {
        if (data.some((v: number) => v !== 0)) pieces.push(data.length);
        if (pieces.length === 25) resolve();
      };
    });
    source.start();
    await context.startRendering();
    await got;
    return pieces;
  });
  expect(sizes).toEqual(Array(25).fill(640));
});
