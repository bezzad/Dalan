// CLI-215. Only the current partial belongs to the recogniser. Everything else belongs to the writer.
import { choose } from "./ask.ts";
import { h } from "./dom.ts";
import type { Language, TextKey } from "./i18n.ts";
import { longPressMs } from "./messages.ts";
import { icon } from "./public.ts";
import { Speech, type SpeechEvent, type SpeechSession, type Word } from "./speech.ts";
import { AudioFailure, audioPackets, type AudioSource, type FileLimits } from "./speech-file.ts";

function writer(box: HTMLTextAreaElement, limit = box.maxLength) {
  let head = box.value, live = "", tail = "", from = 0, until = 0;
  function typed() {
    const now = box.value;
    if (now === head + live + tail) return;
    if (live && now.startsWith(head + live)) tail = now.slice(head.length + live.length);
    else if (live && now.endsWith(live + tail)) head = now.slice(0, now.length - live.length - tail.length);
    else {
      // An edit inside the hypothesis takes ownership of all the words already shown.
      head = now;
      live = tail = "";
      from = until;
    }
  }
  function write(words: Word[], final: boolean) {
    typed();
    let next = "";
    for (const word of words) {
      until = Math.max(until, word.end);
      if ((word.start + word.end) / 2 <= from) continue;
      if (!word.join && (next || (head && !/\s$/.test(head)))) next += " ";
      next += word.text;
    }
    const value = head + next + tail;
    if (limit > 0 && value.length > limit) return false;
    const move = (at: number) => at < head.length ? at : Math.max(head.length, at + next.length - live.length);
    const start = move(box.selectionStart), end = move(box.selectionEnd), direction = box.selectionDirection;
    live = next;
    if (final) { head += live; live = ""; }
    if (box.value !== value) {
      box.value = value;
      box.setSelectionRange(start, end, direction);
      box.dispatchEvent(new Event("input", { bubbles: true }));
      box.scrollTop = box.scrollHeight;
    }
    return true;
  }
  return (event: SpeechEvent) => {
    if (event.type === "eou") return true; // a pause never closes the microphone
    return event.type === "commit" ? write(event.words, true) : write([...event.open, ...event.tail], false);
  };
}

interface Capture {
  file?: { control: HTMLButtonElement; abort: AbortController; output?: HTMLElement };
  stream?: MediaStream;
  context?: AudioContext;
  session?: SpeechSession;
  stopping?: boolean;
  timer?: number;
}

export function dictation(box: HTMLTextAreaElement, language: Language, limits: FileLimits, error: HTMLElement, mic?: HTMLButtonElement) {
  const t = language.t.bind(language);
  const engine = new Speech(limits);
  const button = h("button", { type: "button", class: "dictate" });
  const progress = h("progress", { max: "100", "aria-label": t("dictate") });
  let lang = language.current;
  let run: Capture | undefined, blocked = false, preparing = false;
  let hold = 0, held = false;
  function paintAudio(control: HTMLButtonElement) {
    const active = run?.file?.control === control;
    control.disabled = !active && (blocked || !!run);
    control.title = (active ? t("cancel") + " · " : "") + t("transcribe") + " · " + lang.toUpperCase();
    control.setAttribute("aria-label", control.title);
    control.setAttribute("aria-pressed", String(active));
    control.replaceChildren(icon(active ? "dictateStop" : "dictate"));
    if (active && preparing) control.append(progress);
  }
  function paint() {
    button.closest("main.chat")?.querySelectorAll<HTMLButtonElement>("button.transcribe").forEach(paintAudio);
    if (mic) mic.disabled = blocked || !!run?.file;
    const on = !!run && !run.file && !preparing && !run.stopping;
    const busy = (preparing && !run?.file) || !!run?.stopping;
    button.disabled = blocked || busy || !!run?.file;
    button.setAttribute("aria-pressed", String(on));
    button.setAttribute("aria-busy", String(busy));
    button.title = (busy ? t("loading") : t(on ? "dictateStop" : "dictate")) + " · " + lang.toUpperCase();
    button.setAttribute("aria-label", button.title);
    button.replaceChildren(busy ? progress : icon(on ? "dictateStop" : "dictate"));
  }
  function hush(me: Capture) {
    clearTimeout(me.timer);
    for (const track of me.stream?.getTracks() ?? []) { track.onended = null; track.stop(); }
    void me.context?.close().catch(() => {});
    me.stream = me.context = undefined;
  }
  function cancel() {
    const me = run;
    if (!me) return;
    run = undefined;
    hush(me);
    me.file?.abort.abort();
    me.session?.cancel();
    if (preparing) engine.close();
    preparing = false;
    paint();
  }
  function fail(me: Capture, reason: TextKey = "dictateFailed") {
    if (me !== run) return;
    cancel();
    error.textContent = t(reason);
  }
  function moved(percent?: number) {
    if (percent === undefined) {
      progress.removeAttribute("value");
      progress.removeAttribute("aria-valuenow");
    } else {
      progress.value = percent;
      progress.setAttribute("aria-valuenow", String(percent));
    }
  }
  function alive(me: Capture) {
    clearTimeout(me.timer);
    me.timer = window.setTimeout(() => fail(me), limits.waitSeconds * 1000);
  }
  async function stop() {
    const me = run;
    if (!me || me.stopping) return;
    if (!me.session) return cancel();
    me.stopping = true;
    hush(me);
    moved();
    paint();
    try {
      await me.session.finish();
      if (run === me) cancel();
    } catch { fail(me); }
  }
  async function start() {
    if (run || blocked || document.hidden) return;
    const me: Capture = {};
    run = me;
    error.textContent = "";
    preparing = true;
    moved();
    paint();
    try {
      if (!window.AudioWorkletNode || !window.AudioContext || !navigator.mediaDevices?.getUserMedia ||
          !crypto.subtle || !window.DecompressionStream || !window.WebAssembly || !window.Worker) return fail(me);
      await engine.load(moved);
      if (run !== me) return;
      preparing = false;
      paint();
      alive(me);
      const stream = await navigator.mediaDevices.getUserMedia({ audio: { channelCount: 1 } });
      if (run !== me) { stream.getTracks().forEach(track => track.stop()); return; }
      me.stream = stream;
      for (const track of stream.getTracks()) track.onended = () => { if (me === run) void stop(); };
      const context = me.context = new AudioContext();
      alive(me);
      await context.audioWorklet.addModule("/speech-mic.js");
      if (run !== me) return;
      const node = new AudioWorkletNode(context, "speech-mic");
      const write = writer(box);
      const session = me.session = engine.start(lang, event => {
        if (me === run && !write(event)) fail(me, "textTooLong");
      }, () => fail(me));
      node.port.onmessage = ({ data }) => {
        if (run !== me || me.stopping) return;
        alive(me);
        void session.push(data).catch(() => fail(me));
      };
      context.createMediaStreamSource(stream).connect(node);
      node.connect(context.destination); // silent output keeps WebKit rendering
      await context.resume();
    } catch (reason) {
      if (reason instanceof DOMException && reason.name === "NotAllowedError") fail(me, "micDenied");
      else if (!navigator.onLine && (preparing || me.context)) fail(me, "speechOffline");
      else fail(me);
    }
  }

  // CLI-218 to CLI-220. Reserve the recogniser before the first await, including download and decode.
  async function transcribe(control: HTMLButtonElement, source: AudioSource, output?: HTMLElement) {
    if (run || blocked || document.hidden || !control.isConnected) return;
    const abort = new AbortController();
    const me: Capture = { file: { control, abort, output } };
    run = me;
    error.textContent = "";
    preparing = true;
    moved();
    paint();
    try {
      if (source.size > limits.fileMb * 1024 * 1024) return fail(me, "fileTooBig");
      await engine.load(moved);
      if (run !== me) return;
      preparing = false;
      paint();
      // Player text has no caption limit and never triggers a draft event on the chat input.
      const target = output ? h("textarea") : box;
      const write = writer(target, output ? -1 : limits.captionLength);
      const session = me.session = engine.start(lang, event => {
        if (me !== run) return;
        if (!write(event)) return fail(me, "textTooLong");
        if (output) output.textContent = target.value;
      }, () => fail(me));
      alive(me);
      for await (const packet of audioPackets(source, limits, abort.signal, () => { if (me === run) alive(me); })) {
        if (me !== run) return;
        clearTimeout(me.timer);
        await session.push(packet);
        if (me !== run) return;
        alive(me);
      }
      if (me !== run) return;
      clearTimeout(me.timer);
      await session.finish();
      if (run === me) cancel();
    } catch (reason) {
      fail(me, reason instanceof AudioFailure ? reason.key : navigator.onLine ? "dictateFailed" : "speechOffline");
    }
  }

  async function pick() {
    if (held || run || blocked) return;
    held = true;
    const result = await choose(t, t("languageLabel"), ["showcaseInFa", "showcaseInEn"]);
    if (result) lang = result === "showcaseInFa" ? "fa" : "en";
    paint();
  }
  function bind(control: HTMLButtonElement, press: () => void) {
    control.addEventListener("pointerdown", () => {
      held = false;
      hold = window.setTimeout(() => void pick(), longPressMs);
    });
    for (const name of ["pointerup", "pointerleave", "pointercancel"]) control.addEventListener(name, () => clearTimeout(hold));
    control.oncontextmenu = event => { event.preventDefault(); void pick(); };
    control.onclick = event => { if (!held || !event.detail) press(); };
  }
  bind(button, () => {
    if (run && !run.file) void stop();
    else void start();
  });
  function audioButton(source: AudioSource | (() => void), output?: HTMLElement) {
    const control = h("button", { type: "button", class: "round transcribe" });
    paintAudio(control);
    bind(control, () => {
      if (run?.file?.control === control) cancel();
      else if (typeof source === "function") source();
      else void transcribe(control, source, output);
    });
    return control;
  }
  const close = () => { clearTimeout(hold); cancel(); engine.close(); };
  const visibility = () => { if (document.hidden) close(); };
  document.addEventListener("visibilitychange", visibility);
  window.addEventListener("pagehide", close);
  paint();
  return {
    button, cancel, audioButton,
    refresh() {
      if (run?.file && !run.file.control.isConnected) cancel();
      else paint();
    },
    cancelWithin(parent: HTMLElement) {
      if (run?.file && parent.contains(run.file.control)) cancel();
    },
    /** A send ends only what writes to the message box. The words of a player go on. */
    cancelDraft() { if (!run?.file?.output) cancel(); },
    block(value: boolean) { blocked = value; paint(); },
    dispose() {
      close();
      document.removeEventListener("visibilitychange", visibility);
      window.removeEventListener("pagehide", close);
    },
  };
}
