// Rule: CLI-218
// Rule: CLI-219
// Rule: CLI-220
import { test, expect, type Page, type Request } from "@playwright/test";
import { readFileSync, writeFileSync } from "node:fs";
import { execFileSync } from "node:child_process";

test.use({ serviceWorkers: "block" });
const wav = readFileSync("fixtures/speech/en_us.wav");
const box = (p: Page) => p.locator("form.compose textarea");
const live = (p: Page) => p.locator("form.compose .dictate");
const action = (p: Page) => p.locator(".pending .transcribe");
const pick = (p: Page, buffer = wav, name = "talk.wav", mimeType = "audio/wav") =>
  p.locator("form.compose input[type=file]").setInputFiles({ name, mimeType, buffer });

// Playwright gives no body for a Blob upload in WebKit, so read what the page hands to fetch.
const sent = async (p: Page) => Buffer.from(await p.evaluate(async () => {
  const bytes = new Uint8Array(await (window as any).probe.sent.arrayBuffer());
  let text = "";
  for (const byte of bytes) text += String.fromCharCode(byte);
  return btoa(text);
}), "base64");

async function chat(page: Page, lang = "en", theme = "light") {
  await page.setViewportSize({ width: 320, height: 740 });
  await page.addInitScript(({ lang, theme }) => {
    localStorage.setItem("dalan.lang", lang);
    localStorage.setItem("dalan.theme", theme);
  }, { lang, theme });
  const uploads: Request[] = [];
  page.on("request", r => {
    if (r.method() === "POST" && /\/(files|messages)$/.test(r.url())) uploads.push(r);
  });
  await page.goto("/@mofidbot");
  await expect(box(page)).toBeVisible();
  return uploads;
}

// Hold the second acknowledgement to prove a partial is visible before finish and no third chunk can queue.
async function controlled(page: Page) {
  await page.route("**/sample.wav", r => r.fulfill({ contentType: "audio/wav", body: wav }));
  await page.addInitScript(() => {
    const w = window as any;
    const f: any = w.probe = { loads: 0, pushes: 0, drops: 0, tracks: 0, stall: false };
    const send = window.fetch;
    window.fetch = (input, init) => {
      if (init?.body instanceof Blob) f.sent = init.body;
      return send(input, init);
    };
    w.Worker = class {
      onmessage: any;
      terminate() {}
      postMessage(m: any) {
        const reply = (data: any) => queueMicrotask(() => this.onmessage?.({ data: { n: m.n, ...data } }));
        if (m.t === "load") { f.loads++; if (!f.stall) reply({ t: "ready" }); }
        if (m.t === "drop") f.drops++;
        if (m.t === "start") f.pushes = 0;
        if (m.t === "pcm") {
          f.pushes++;
          const ack = () => reply({ t: "words", samples: m.pcm.length, events: f.pushes <= 2 ?
            [{ type: "partial", open: [{ text: f.pushes === 1 ? "part" : "later", start: 0, end: 1 }], tail: [] }] : [] });
          if (f.pushes === 2) f.release = ack;
          else ack();
        }
        if (m.t === "stop") reply({ t: "end", events: [{ type: "commit", words: [{ text: "complete", start: 0, end: 1 }] }] });
      }
    };
    Object.defineProperty(navigator, "mediaDevices", { value: { getUserMedia: async () => {
      f.tracks++;
      return { getTracks: () => [{ stop: () => f.tracks-- }] };
    } } });
    w.MediaRecorder = class extends EventTarget {
      static isTypeSupported() { return true; }
      mimeType = "audio/wav";
      state = "inactive";
      start() { this.state = "recording"; }
      stop() {
        this.state = "inactive";
        this.dispatchEvent(Object.assign(new Event("dataavailable"), { data: f.audio }));
        this.dispatchEvent(new Event("stop"));
      }
    };
  });
}
const held = (p: Page) => expect.poll(() => p.evaluate(() => (window as any).probe.pushes)).toBe(2);
const resume = (p: Page) => p.evaluate(() => (window as any).probe.release());

for (const [route, lang, theme] of [["pick", "en", "light"], ["paste", "fa", "light"], ["drop", "fa", "dark"], ["pick", "en", "dark"]]) {
  test(`CLI-218 CLI-220 ${route} preserves original, edits and explicit Send, ${lang} ${theme}`, async ({ page }) => {
    await controlled(page);
    const uploads = await chat(page, lang, theme);
    await box(page).fill("typed");
    if (route === "pick") await pick(page);
    else await box(page).evaluate(async (el, route) => {
      const transfer = new DataTransfer();
      transfer.items.add(new File([await (await fetch("/sample.wav")).blob()], "talk.wav", { type: "audio/wav" }));
      el.dispatchEvent(Object.assign(new Event(route, { bubbles: true, cancelable: true }),
        route === "paste" ? { clipboardData: transfer } : { dataTransfer: transfer }));
    }, route);
    await expect(page.locator(".pending")).toBeVisible();
    await expect(action(page)).toHaveCount(1);
    expect(await page.evaluate(() => (window as any).probe.loads)).toBe(0);
    await action(page).click();
    await held(page);
    await expect(box(page)).toHaveValue("typed part");
    await expect(live(page)).toBeDisabled();
    await box(page).fill("typed part edit");
    expect(await page.evaluate(() => (window as any).probe.pushes)).toBe(2);
    // The page itself scrolls in neither direction; only the messages do.
    expect(await page.evaluate(() => {
      const root = document.documentElement;
      return { width: root.scrollWidth, height: root.scrollHeight };
    })).toEqual({ width: 320, height: 740 });
    await resume(page);
    await expect(box(page)).toHaveValue("typed complete edit");
    await expect(live(page)).toBeEnabled();
    expect(uploads).toHaveLength(0);
    await page.locator("form.compose button[type=submit]").click();
    await expect.poll(() => uploads.length).toBe(1);
    expect(decodeURIComponent(uploads[0].headers()["x-caption"])).toBe("typed complete edit");
    expect((await sent(page)).equals(wav)).toBe(true);
  });
}

test("CLI-218 record to an editable caption and send as a voice only on request", async ({ page }) => {
  await controlled(page);
  const uploads = await chat(page);
  await page.evaluate(async () => { (window as any).probe.audio = await (await fetch("/sample.wav")).blob(); });
  await page.locator("form.compose .mic").click();
  const button = page.locator(".recording .transcribe");
  await expect(button).toBeVisible();
  const centers = await page.locator(".recording button").evaluateAll(nodes => nodes.map(n => {
    const r = n.getBoundingClientRect(); return r.y + r.height / 2;
  }));
  expect(Math.max(...centers) - Math.min(...centers)).toBeLessThanOrEqual(1);
  await button.click();
  await held(page);
  expect(await page.evaluate(() => (window as any).probe.tracks)).toBe(0);
  await expect(box(page)).toHaveValue("part");
  await resume(page);
  await expect(box(page)).toHaveValue("complete");
  expect(uploads).toHaveLength(0);
  await box(page).fill("edited");
  await page.locator("form.compose button[type=submit]").click();
  await expect.poll(() => uploads.length).toBe(1);
  expect(Number(uploads[0].headers()["x-voice-duration"])).toBeGreaterThan(0);
  expect(uploads[0].headers()["x-caption"]).toBe("edited");
  expect((await sent(page)).equals(wav)).toBe(true);
});

for (const kind of ["voice", "audio"]) {
  test(`CLI-219 CLI-220 read a ${kind} under its player and keep the draft`, async ({ page }) => {
    await controlled(page);
    let reads = 0;
    await page.route("**/api/bots/4/messages*", r => r.fulfill({ json: { pinned: null, messages: [
      { id: 1, version: 1, from: kind === "voice" ? "user" : "bot", text: "", date: "2026-11-28T20:00:00Z",
        file: { kind, id: "clip", name: "test.wav", type: "audio/wav", size: wav.length, duration: 7 } },
      { id: 2, version: 2, from: "bot", text: "hello", date: "2026-11-28T20:00:01Z", reply_keyboard: [["Hi"]] },
    ] } }));
    await page.route("**/api/bots/4/files/clip", r => {
      reads++;
      return r.fulfill({ contentType: "audio/wav", body: wav });
    });
    const uploads = await chat(page, kind === "voice" ? "fa" : "en", kind === "voice" ? "dark" : "light");
    const item = page.locator('.messages li[data-id="1"]');
    await expect(item.locator(".player." + kind)).toBeVisible();
    await box(page).fill("mine");
    await expect(item.locator(".transcribe")).toHaveCount(1);
    expect(reads).toBe(0);
    await item.locator(".transcribe").click();
    await held(page);
    const words = item.locator(".transcript");
    await expect(words).toHaveText("part");
    expect((await words.boundingBox())!.y).toBeGreaterThan((await item.locator(".player").boundingBox())!.y);
    await page.locator("form.compose .key-toggle").click();
    await expect(words).toHaveText("part");
    await resume(page);
    await expect(words).toHaveText("complete");
    await expect(box(page)).toHaveValue("mine");
    expect(uploads).toHaveLength(0);
    // The page itself scrolls in neither direction; only the messages do.
    expect(await page.evaluate(() => {
      const root = document.documentElement;
      return { width: root.scrollWidth, height: root.scrollHeight };
    })).toEqual({ width: 320, height: 740 });
  });
}

test("CLI-219 CLI-220 a send and a download slower than the wait limit do not stop a player's words", async ({ page }) => {
  await controlled(page);
  await page.route("**/api/settings", async route => {
    const json = await (await route.fetch()).json();
    await route.fulfill({ json: { ...json, speech_wait_seconds: 2 } });
  });
  await page.route("**/api/bots/4/messages*", r => r.request().method() === "POST" ?
    r.fulfill({ json: { id: 2, version: 2, from: "user", text: "sent", date: "2026-11-28T20:00:01Z" } }) :
    r.fulfill({ json: { pinned: null, messages: [{ id: 1, version: 1, from: "bot", text: "", date: "2026-11-28T20:00:00Z",
      file: { kind: "audio", id: "clip", name: "test.wav", type: "audio/wav", size: wav.length, duration: 7 } }] } }));
  // Bytes keep coming for longer than the limit, with no gap as long as it.
  await page.addInitScript(() => {
    const load = window.fetch;
    window.fetch = async (...args) => {
      const response = await load(...args);
      if (!String(args[0]).endsWith("/files/clip")) return response;
      const bytes = new Uint8Array(await response.arrayBuffer()), part = Math.ceil(bytes.length / 5);
      let at = 0;
      return new Response(new ReadableStream({ async pull(to) {
        if (at >= bytes.length) return to.close();
        await new Promise(done => setTimeout(done, 600));
        to.enqueue(bytes.slice(at, at += part));
      } }), { headers: { "content-type": "audio/wav" } });
    };
  });
  await page.route("**/api/bots/4/files/clip", r => r.fulfill({ contentType: "audio/wav", body: wav }));
  await chat(page);
  const words = page.locator('.messages li[data-id="1"] .transcript');
  await page.locator('.messages li[data-id="1"] .transcribe').click();
  await box(page).fill("sent");
  await page.locator("form.compose button[type=submit]").click();
  await expect(page.locator('.messages li[data-id="2"]')).toBeVisible();
  await held(page);
  await expect(words).toHaveText("part");
  await resume(page);
  await expect(words).toHaveText("complete");
  await expect(box(page)).toHaveValue("");
});

test("CLI-220 cancel while loading, then cancel a long file, ignore late words and reuse for live speech", async ({ page }, info) => {
  test.setTimeout(90_000);
  await controlled(page);
  const uploads = await chat(page);
  const path = info.outputPath("long.wav");
  execFileSync("ffmpeg", ["-loglevel", "error", "-stream_loop", "19", "-i", "fixtures/speech/en_us.wav",
    "-ar", "16000", "-ac", "1", path]);
  await page.evaluate(() => { (window as any).probe.stall = true; });
  await pick(page, readFileSync(path));
  await expect(action(page)).toHaveCount(1);
  await action(page).click();
  await expect.poll(() => page.evaluate(() => (window as any).probe.loads)).toBe(1);
  await expect(action(page)).toHaveAccessibleName(/Cancel/);
  await action(page).click();
  await expect(live(page)).toBeEnabled();
  await page.evaluate(() => { (window as any).probe.stall = false; });
  await action(page).click();
  await held(page);
  await expect(box(page)).toHaveValue("part");
  await action(page).click();
  await expect(live(page)).toBeEnabled();
  await resume(page);
  await expect(box(page)).toHaveValue("part");
  expect(await page.evaluate(() => (window as any).probe.drops)).toBe(1);
  await page.evaluate(() => {
    const w = window as any;
    w.AudioContext = class {
      audioWorklet = { addModule: async () => {} };
      createMediaStreamSource() { return { connect() {} }; }
      async resume() {}
      async close() {}
    };
    w.AudioWorkletNode = class { port = {}; connect() {} };
  });
  await live(page).click();
  await expect(live(page)).toHaveAttribute("aria-pressed", "true");
  await expect(action(page)).toBeDisabled();
  await live(page).click();
  await expect(action(page)).toBeEnabled();
  // The same file again, now to its end: about 1.7 minutes in 40 ms pieces while the page keeps drawing.
  await page.evaluate(() => {
    const w = window as any;
    w.gap = 0;
    let last = performance.now();
    (function tick() { const now = performance.now(); w.gap = Math.max(w.gap, now - last); last = now; requestAnimationFrame(tick); })();
  });
  await action(page).click();
  await held(page);
  await resume(page);
  await expect(live(page)).toBeEnabled({ timeout: 60_000 });
  await expect(box(page)).toHaveValue(/complete$/);
  expect(await page.evaluate(() => (window as any).probe.pushes)).toBeGreaterThan(2000);
  const gap = await page.evaluate(() => (window as any).gap);
  console.log("CLI-220 long file, longest frame gap", Math.round(gap), "ms");
  expect(gap).toBeLessThan(1000);
  expect(await page.evaluate(() => (window as any).probe.loads)).toBe(2); // cancelled load + one ready model
  expect(uploads).toHaveLength(0);
});

for (const issue of ["size", "duration", "broken"]) {
  test(`CLI-220 ${issue} refuses recognition but leaves the attachment`, async ({ page }) => {
    await controlled(page);
    await page.route("**/api/settings", async route => {
      const json = await (await route.fetch()).json();
      await route.fulfill({ json: { ...json, speech_file_mb: 1, speech_file_seconds: 2 } });
    });
    const uploads = await chat(page);
    await pick(page, issue === "size" ? Buffer.alloc(1024 * 1024 + 1) : issue === "broken" ? Buffer.from("broken") : wav);
    await expect(action(page)).toHaveCount(1);
    await action(page).click();
    await expect(page.locator("p.error").filter({ hasText: /./ })).toHaveText(issue === "broken" ?
      "This browser cannot decode this audio." : issue === "size" ? "This file is too big." : "This audio is too long.");
    await expect(page.locator(".pending")).toBeVisible();
    await expect(live(page)).toBeEnabled();
    expect(await page.evaluate(() => (window as any).probe.pushes)).toBe(0);
    expect(uploads).toHaveLength(0);
  });
}

// Compare against a separate native decode probe. A generic failure on a decodable format must fail CI.
for (const [ext, codec, mime] of [["ogg", "libvorbis", "ogg"], ["opus", "libopus", "ogg"], ["mp3", "libmp3lame", "mpeg"],
  ["wav", "pcm_s16le", "wav"], ["m4a", "aac", "mp4"], ["webm", "libopus", "webm"]]) {
  test(`CLI-218 CLI-220 real browser decoder and TinyASR ${ext}`, async ({ page, browserName }, info) => {
    test.setTimeout(120_000);
    const lang = ext === "wav" ? "fa" : "en";
    const path = info.outputPath("speech." + ext);
    execFileSync("ffmpeg", ["-loglevel", "error", "-i", "fixtures/speech/" + (lang === "fa" ? "fa_ir" : "en_us") + ".wav",
      "-ar", "48000", "-ac", "2", "-c:a", codec, path]);
    const uploads = await chat(page, lang);
    const buffer = readFileSync(path);
    await page.route("**/probe." + ext, r => r.fulfill({ contentType: "audio/" + mime, body: buffer }));
    const supported = await page.evaluate(async ext => {
      const bytes = await (await fetch("/probe." + ext)).arrayBuffer();
      return new OfflineAudioContext(1, 16000, 16000).decodeAudioData(bytes).then(b => b.duration, () => 0);
    }, ext);
    await pick(page, buffer, "speech." + ext, "audio/" + mime);
    await expect(action(page)).toHaveCount(1);
    if (!supported) {
      expect(ext).not.toBe("wav");
      await action(page).click();
      await expect(page.locator("p.error").filter({ hasText: /./ })).toHaveText("This browser cannot decode this audio.");
      console.log("CLI-220", browserName, ext, "native decode unavailable");
    } else {
      await page.evaluate(() => {
        const w = window as any;
        const stats = w.stats = { samples: 0, first: 0, stopped: false, start: 0, elapsed: 0, loads: 0 };
        const post = Worker.prototype.postMessage;
        Worker.prototype.postMessage = function (m: any, ...rest: any[]) {
          if (m.t === "load") stats.loads++;
          if (m.t === "pcm") {
            if (!stats.start) stats.start = performance.now();
            stats.samples += m.pcm.length;
          }
          if (m.t === "stop") { stats.stopped = true; stats.elapsed = performance.now() - stats.start; }
          return Reflect.apply(post, this, [m, ...rest]);
        };
        document.querySelector("form.compose textarea")!.addEventListener("input", () => {
          if (!stats.stopped && !stats.first && document.querySelector<HTMLTextAreaElement>("form.compose textarea")!.value.trim())
            stats.first = stats.samples / 16000;
        });
      });
      await action(page).click();
      await expect(live(page)).toBeDisabled();
      await expect(live(page)).toBeEnabled({ timeout: 100_000 });
      const timing = await page.evaluate(() => (window as any).stats);
      console.log("CLI-220", browserName, ext, lang, JSON.stringify(timing));
      expect(timing.loads).toBe(1);
      expect(timing.first).toBeGreaterThan(0);
      expect(timing.first).toBeLessThan(supported);
      expect(Math.abs(timing.samples / 16000 - supported)).toBeLessThan(0.1);
      expect(timing.stopped).toBe(true);
      await expect(box(page)).toHaveValue(lang === "fa" ? /مسابقه|دسامبر|سال/ : /someone|miles|satellite/i);
    }
    expect(uploads).toHaveLength(0);
  });
}

// The browser without WebCodecs decodes a whole file at once, so a header that lies about the length must not get there.
for (const [seconds, decodes] of [[2, 0], [600, 1]]) {
  test(`CLI-220 a header that states a short length, limit ${seconds} seconds`, async ({ page }, info) => {
    await controlled(page);
    await page.addInitScript(() => {
      const w = window as any;
      w.AudioDecoder = undefined;
      w.decodes = 0;
      const whole = OfflineAudioContext.prototype.decodeAudioData;
      OfflineAudioContext.prototype.decodeAudioData = function (...args: any[]) {
        w.decodes++;
        return Reflect.apply(whole, this, args);
      };
    });
    await page.route("**/api/settings", async route => {
      const json = await (await route.fetch()).json();
      await route.fulfill({ json: { ...json, speech_file_seconds: seconds } });
    });
    const path = info.outputPath("doctored.webm");
    execFileSync("ffmpeg", ["-loglevel", "error", "-i", "fixtures/speech/en_us.wav", "-c:a", "libopus", path]);
    const file = readFileSync(path);
    // The Duration element (0x4489, an 8-byte float in milliseconds) now states one second.
    const at = file.indexOf(Buffer.from([0x44, 0x89, 0x88]));
    expect(at).toBeGreaterThan(0);
    file.writeDoubleBE(1000, at + 3);
    // Verify the fixture independently of the app, without decoding it.
    writeFileSync(path, file);
    const probe = JSON.parse(execFileSync("ffprobe", ["-v", "error", "-show_entries",
      "format=duration:packet=pts_time", "-of", "json", path], { encoding: "utf8" }));
    expect(Number(probe.format.duration)).toBe(1);
    expect(Number(probe.packets.at(-1).pts_time)).toBeGreaterThan(2);
    const uploads = await chat(page);
    await pick(page, file, "doctored.webm", "audio/webm");
    await action(page).click();
    if (decodes) await expect(box(page)).toHaveValue("part");
    else {
      await expect(page.locator("p.error").filter({ hasText: /./ })).toHaveText("This audio is too long.");
      expect(await page.evaluate(() => (window as any).probe.pushes)).toBe(0);
      await expect(page.locator(".pending")).toBeVisible();
    }
    expect(await page.evaluate(() => (window as any).decodes)).toBe(decodes);
    expect(uploads).toHaveLength(0);
  });
}

// Pictures for the owner's report, from made-up data: a Persian phone.
test("CLI-218 CLI-219 pictures of the voice button and the editable caption", async ({ page, browserName }) => {
  const shots = `test-results/transcription-shots/${browserName}`;
  await controlled(page);
  await page.route("**/api/bots/4/messages*", r => r.fulfill({ json: { pinned: null, messages: [
    { id: 1, version: 1, from: "bot", text: "سلام، پیام صوتی خود را بفرستید.", date: "2026-11-28T20:00:00Z" },
    { id: 2, version: 2, from: "user", text: "", date: "2026-11-28T20:00:05Z",
      file: { kind: "voice", id: "clip", name: "voice.wav", type: "audio/wav", size: wav.length, duration: 7 } },
  ] } }));
  await page.route("**/api/bots/4/files/clip", r => r.fulfill({ contentType: "audio/wav", body: wav }));
  await chat(page, "fa");
  await page.setViewportSize({ width: 390, height: 844 });
  await expect(page.locator('.messages li[data-id="2"] .transcribe')).toBeVisible();
  await page.screenshot({ path: `${shots}/voice-button.png` });
  await pick(page);
  await action(page).click();
  await held(page);
  await resume(page);
  await expect(live(page)).toBeEnabled();
  await box(page).fill("سلام، فردا ساعت ده جلسه داریم.");
  await page.screenshot({ path: `${shots}/editable-caption.png` });
});
