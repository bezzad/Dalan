// CLI-217. A loaded model serves one session at a time. No dependency on the microphone or composer.
import { files } from "./speech-pack.ts";

export interface SpeechLimits { packMb: number; loadSeconds: number; waitSeconds: number; idleSeconds?: number }
export interface Word { text: string; start: number; end: number; join?: boolean }
export type SpeechEvent = { type: "partial"; open: Word[]; tail: Word[] }
  | { type: "commit"; words: Word[] } | { type: "eou"; at: number; p: number };
export interface SpeechSession {
  push(pcm: Float32Array<ArrayBuffer>): Promise<void>;
  finish(): Promise<void>;
  cancel(): void;
}

export class Speech {
  limits: SpeechLimits;
  private worker?: Worker;
  private loading?: Promise<void>;
  private rejectLoad?: (reason: Error) => void;
  private timer = 0;
  private idle = 0;
  private progress?: (percent?: number) => void;
  private sequence = 0;
  private active?: { cancel(): void; fail(error: Error): void };

  constructor(limits: SpeechLimits) { this.limits = limits; }

  /** CLI-222: the idle time runs from the last use while no session does. A limit kept without it never ends it. */
  private rest() {
    clearTimeout(this.idle);
    const seconds = this.limits.idleSeconds ?? 0;
    if (seconds > 0 && this.worker && !this.rejectLoad && !this.active) this.idle = window.setTimeout(() => this.close(), seconds * 1000);
  }

  /** A load that is still running is stopped; a loaded engine stays. */
  abandon() {
    if (this.rejectLoad) this.close();
  }

  load(progress: (percent?: number) => void): Promise<void> {
    this.progress = progress; // the last one to ask sees it
    if (this.loading) {
      this.rest();
      return this.loading;
    }
    const worker = this.worker = new Worker("/speech-worker.js", { type: "module" });
    const moved = (percent?: number) => {
      clearTimeout(this.timer);
      this.timer = window.setTimeout(() => this.close(Error("load timeout")), this.limits.loadSeconds * 1000);
      this.progress?.(percent);
    };
    this.loading = new Promise<void>((resolve, reject) => {
      this.rejectLoad = reject;
      worker.onerror = event => {
        event.preventDefault();
        if (worker === this.worker) this.close(Error(event.message));
      };
      worker.onmessage = ({ data }) => {
        if (worker !== this.worker) return;
        if (data.t === "progress") moved(data.percent);
        if (data.t === "error") this.close(Error(data.reason));
        if (data.t === "ready") {
          clearTimeout(this.timer);
          this.rejectLoad = undefined;
          this.progress = undefined;
          this.rest();
          resolve();
        }
      };
      moved();
      worker.postMessage({ t: "load", files: { ...files }, limit: this.limits.packMb * 1024 * 1024 });
    });
    return this.loading;
  }

  start(lang: "fa" | "en", receive: (event: SpeechEvent) => void, failed: (error: Error) => void): SpeechSession {
    const worker = this.worker;
    if (!worker || this.rejectLoad || this.active) throw Error("Speech is not ready");
    const n = ++this.sequence;
    const pending: PromiseWithResolvers<void>[] = [];
    let finished = false, queued = 0;
    const wait = this.limits.waitSeconds * 1000;
    const watch = () => {
      clearTimeout(this.timer);
      if (pending.length) this.timer = window.setTimeout(() => this.close(Error("speech timeout")), wait);
    };
    const release = (error?: Error) => {
      if (this.active !== active) return;
      clearTimeout(this.timer);
      this.active = undefined;
      // Do not retain the last file, writer or capture through the idle worker.
      worker.onmessage = null;
      for (const item of pending.splice(0)) item.reject(error ?? Error("cancelled"));
      if (error) failed(error);
      this.rest();
    };
    const active = this.active = {
      cancel: () => {
        if (this.active !== active) return;
        worker.postMessage({ t: "drop", n });
        release();
      },
      fail: (error: Error) => release(error),
    };
    worker.onmessage = ({ data }) => {
      if (this.active !== active || data.n !== n) return;
      if (data.t === "error") return this.close(Error(data.reason));
      for (const event of data.events) receive(event);
      if (this.active !== active) return;
      queued -= data.samples ?? 0;
      pending.shift()?.resolve();
      watch();
      if (data.t === "end") release();
    };
    clearTimeout(this.idle);
    worker.postMessage({ t: "start", n, lang });
    const send = (pcm?: Float32Array<ArrayBuffer>) => {
      if (finished || this.active !== active) return Promise.reject(Error("closed"));
      const item = Promise.withResolvers<void>();
      pending.push(item);
      if (pending.length === 1) watch();
      if (pcm) {
        queued += pcm.length;
        // Bound the lag even if a slow device keeps acknowledging older chunks.
        if (queued > wait * 16) this.close(Error("speech backlog"));
        else worker.postMessage({ t: "pcm", n, pcm }, [pcm.buffer]);
      } else {
        finished = true;
        worker.postMessage({ t: "stop", n });
      }
      return item.promise;
    };
    return { push: send, finish: () => send(), cancel: active.cancel };
  }

  close(error = Error("closed")) {
    clearTimeout(this.timer);
    clearTimeout(this.idle);
    this.progress = undefined;
    this.worker?.terminate();
    this.worker = undefined;
    this.loading = undefined;
    this.rejectLoad?.(error);
    this.rejectLoad = undefined;
    this.active?.fail(error);
  }
}

let page: Speech | undefined;
/** CLI-222: one engine for the page, shared by dictation and files. Only the loaded model outlives a chat. */
export function pageSpeech(limits: SpeechLimits): Speech {
  page ??= new Speech(limits);
  page.limits = limits;
  return page;
}
/** Logout, or a session that ended. */
export function closeSpeech() {
  page?.close();
}
