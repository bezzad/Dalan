// CLI-216, CLI-217. TinyASR v10 C API. The worker has no runtime imports.
import type { SpeechFile, files } from "./speech-pack.ts";
import type { SpeechEvent } from "./speech.ts";

interface Engine {
  memory: WebAssembly.Memory;
  tinyasr_alloc(size: number): number;
  tinyasr_dealloc(at: number, size: number): void;
  tinyasr_load(model: number, size: number, vad: number, length: number, why: number, cap: number): number;
  tinyasr_clock(): number;
  tinyasr_session_new(models: number, lang: number, clock: number, beam: number, low: number, why: number, cap: number): number;
  tinyasr_session_push(session: number, at: number, samples: number): number;
  tinyasr_session_finish(session: number): number;
  tinyasr_session_free(session: number): void;
}

const database = "dalan-speech";
// One slot per file, even across versions. Storage may be disabled or full.
function storage(slot: string, value?: ArrayBuffer): Promise<ArrayBuffer | null> {
  return new Promise<ArrayBuffer | null>((resolve, reject) => {
    const open = indexedDB.open(database, 1);
    open.onupgradeneeded = () => open.result.createObjectStore("files");
    open.onerror = () => reject(open.error);
    open.onsuccess = () => {
      const db = open.result;
      try {
        const tx = db.transaction("files", value ? "readwrite" : "readonly");
        const store = tx.objectStore("files");
        const request = value ? store.put(value, slot) : store.get(slot);
        tx.oncomplete = () => resolve(value ? null : request.result);
        tx.onabort = () => reject(tx.error);
      } catch (error) { reject(error); }
      finally { db.close(); }
    };
  }).catch(() => null);
}

async function valid(file: SpeechFile, bytes: ArrayBuffer | null) {
  if (bytes?.byteLength !== file.size) return false;
  const digest = new Uint8Array(await crypto.subtle.digest("SHA-256", bytes));
  return Array.from(digest, b => b.toString(16).padStart(2, "0")).join("") === file.v;
}

async function take(slot: string, file: SpeechFile, progress: (received: number) => void): Promise<ArrayBuffer> {
  const kept = await storage(slot);
  if (kept && await valid(file, kept)) return kept;
  if (!navigator.onLine) throw Error("offline");
  progress(0);
  const response = await fetch(file.url + "?v=" + file.v, { mode: "same-origin", redirect: "error", cache: "no-store" });
  if (!response.ok || !response.body) throw Error("HTTP " + response.status);
  const bytes = new Uint8Array(file.size), reader = response.body.getReader();
  let at = 0;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    bytes.set(value, at);
    at += value.length;
    progress(at);
  }
  if (at !== file.size || !await valid(file, bytes.buffer)) throw Error("SHA-256");
  await storage(slot, bytes.buffer);
  return bytes.buffer;
}

let engine: Engine, models = 0, session = 0, current = 0;
const memory = () => new Uint8Array(engine.memory.buffer); // growth invalidates old views
function room(size: number) {
  const at = engine.tinyasr_alloc(size);
  if (!at) throw Error("allocation");
  return at;
}
function read(at: number): string {
  if (!at) throw Error("TinyASR");
  const bytes = memory();
  return new TextDecoder().decode(bytes.subarray(at, bytes.indexOf(0, at)));
}
function make(create: (why: number, size: number) => number) {
  const size = 256, why = room(size);
  try {
    memory().fill(0, why, why + size);
    const handle = create(why, size);
    if (!handle) throw Error(read(why));
    return handle;
  } finally { engine.tinyasr_dealloc(why, size); }
}

// The verified gzip trailer gives the unpacked size. Stream directly into WASM memory.
async function unpack(bytes: ArrayBuffer): Promise<[number, number]> {
  const size = new DataView(bytes).getUint32(bytes.byteLength - 4, true), at = room(size);
  const reader = new Blob([bytes]).stream().pipeThrough(new DecompressionStream("gzip")).getReader();
  let offset = 0;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    if (offset + value.length > size) throw Error("size");
    memory().set(value, at + offset);
    offset += value.length;
  }
  if (offset !== size) throw Error("size");
  return [at, size];
}

// Probe relaxed SIMD here, where the CSP permits WebAssembly.
const relaxed = new Uint8Array([0,97,115,109,1,0,0,0,1,5,1,96,0,1,123,3,2,1,0,10,15,1,13,0,65,1,253,15,65,2,253,15,253,128,2,11]);
async function load(pack: typeof files, limit: number) {
  const binary = WebAssembly.validate(relaxed) ? pack.relaxed : pack.plain;
  const total = binary.size + pack.vad.size + pack.model.size;
  if (total > limit) throw Error("pack limit");
  let got = 0;
  async function get(slot: string, file: SpeechFile) {
    const bytes = await take(slot, file, n => postMessage({ t: "progress", percent: Math.floor((got + n) * 100 / total) }));
    got += file.size;
    postMessage({ t: "progress" });
    return bytes;
  }
  const wasm = await WebAssembly.instantiate(await get("engine", binary), { env: { now: () => performance.now() / 1000 } });
  engine = wasm.instance.exports as unknown as Engine;
  const vad = await unpack(await get("vad", pack.vad));
  const model = await unpack(await get("model", pack.model));
  models = make((why, size) => engine.tinyasr_load(...model, ...vad, why, size));
  engine.tinyasr_dealloc(...model);
  engine.tinyasr_dealloc(...vad);
  postMessage({ t: "ready" });
}

function end() {
  if (session) engine.tinyasr_session_free(session);
  session = current = 0;
}

function push(pcm: Float32Array) {
  const at = room(pcm.byteLength);
  try {
    new Float32Array(engine.memory.buffer, at, pcm.length).set(pcm);
    return read(engine.tinyasr_session_push(session, at, pcm.length));
  } finally { engine.tinyasr_dealloc(at, pcm.byteLength); }
}

// The page awaits ready before start. All session calls are synchronous and ordered.
self.onmessage = async ({ data: m }) => {
  const n = m.n;
  try {
    if (m.t === "load") {
      const bring = () => load(m.files, m.limit);
      await (navigator.locks ? navigator.locks.request(database, bring) : bring());
    } else if (m.t === "start") {
      end();
      const code = new TextEncoder().encode(m.lang + "\0"), at = room(code.length);
      memory().set(code, at);
      session = make((why, size) => engine.tinyasr_session_new(models, at, engine.tinyasr_clock(), 0, 0, why, size));
      engine.tinyasr_dealloc(at, code.length);
      current = n;
    } else if (n === current && session) {
      if (m.t === "drop") return end();
      const finish = m.t === "stop";
      const events: SpeechEvent[] = JSON.parse(finish ? read(engine.tinyasr_session_finish(session)) : push(m.pcm));
      postMessage({ t: finish ? "end" : "words", n, events, samples: m.pcm?.length });
      if (finish) end();
    }
  } catch (error) { postMessage({ t: "error", n, reason: String(error).slice(0, 100) }); }
};
