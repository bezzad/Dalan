// CLI-220. Browser audio input for the existing streaming recogniser.
import { SpeechPcm } from "./speech-pcm.ts";
import type { SpeechLimits } from "./speech.ts";

export interface FileLimits extends SpeechLimits {
  fileMb: number;
  fileSeconds: number;
  captionLength: number;
}

export type AudioSource = File | { url: string; size: number; duration?: number };
export class AudioFailure extends Error {
  key: "fileTooBig" | "audioTooLong" | "audioUnsupported";
  constructor(key: AudioFailure["key"]) { super(key); this.key = key; }
}

async function sourceBlob(source: AudioSource, limits: FileLimits, signal: AbortSignal, moved: () => void) {
  const max = limits.fileMb * 1024 * 1024;
  if (source.size > max) throw new AudioFailure("fileTooBig");
  if (source instanceof File) return source;
  if (source.duration && source.duration > limits.fileSeconds) throw new AudioFailure("audioTooLong");
  // Only the existing same-origin message download. Check the actual bytes as well as file metadata.
  const response = await fetch(source.url, { mode: "same-origin", redirect: "error", cache: "no-store", signal });
  if (!response.ok || !response.body) throw Error("download");
  const reader = response.body.getReader();
  const parts: BlobPart[] = [];
  let size = 0;
  try {
    for (;;) {
      const { value, done } = await reader.read();
      if (done) return new Blob(parts, { type: response.headers.get("content-type") ?? "" });
      size += value.byteLength;
      if (size > max) throw new AudioFailure("fileTooBig");
      parts.push(value);
      moved(); // a slow download is not a stuck one
    }
  } finally { await reader.cancel().catch(() => {}); }
}

async function* buffers(media: typeof import("mediabunny"), blob: Blob, limits: FileLimits, signal: AbortSignal) {
  const input = new media.Input({ source: new media.BlobSource(blob),
    formats: [media.WAVE, media.OGG, media.MP3, media.MP4, media.WEBM] });
  const dispose = () => input.dispose();
  signal.addEventListener("abort", dispose, { once: true });
  try {
    const track = await input.getPrimaryAudioTrack();
    if (!track) throw new AudioFailure("audioUnsupported");
    const duration = await track.getDurationFromMetadata() ?? await track.computeDuration();
    if (duration > limits.fileSeconds) throw new AudioFailure("audioTooLong");
    if (await track.canDecode()) {
      // The sink pulls bounded packets from the Blob and pauses with its consumer.
      for await (const { buffer } of new media.AudioBufferSink(track).buffers()) yield buffer;
    } else {
      // Some browsers expose a codec only through Web Audio, which decodes all of it at once.
      // The header can name any length, so measure the packets first.
      const real = await track.computeDuration();
      if (!(real > 0)) throw new AudioFailure("audioUnsupported");
      if (real > limits.fileSeconds) throw new AudioFailure("audioTooLong");
      const data = await blob.arrayBuffer();
      signal.throwIfAborted();
      yield await new OfflineAudioContext(1, 1, 16000).decodeAudioData(data);
    }
  } finally {
    signal.removeEventListener("abort", dispose);
    if (!input.disposed) dispose();
  }
}

export async function* audioPackets(source: AudioSource, limits: FileLimits, signal: AbortSignal, moved: () => void) {
  const blob = await sourceBlob(source, limits, signal, moved);
  // Outside the try: a failed load is a network fault, not an unknown format.
  const moduleUrl = "/speech/mediabunny.js";
  const media = await import(moduleUrl);
  signal.throwIfAborted();
  let pcm: SpeechPcm | undefined, rate = 0, frames = 0;
  try {
    for await (const buffer of buffers(media, blob, limits, signal)) {
      signal.throwIfAborted();
      if (!pcm) pcm = new SpeechPcm(rate = buffer.sampleRate);
      if (rate !== buffer.sampleRate) throw new AudioFailure("audioUnsupported");
      frames += buffer.length;
      if (frames > rate * limits.fileSeconds) throw new AudioFailure("audioTooLong");
      const planes = Array.from({ length: buffer.numberOfChannels }, (_, i) => buffer.getChannelData(i));
      for (const piece of pcm.packets(planes)) {
        signal.throwIfAborted();
        yield piece;
      }
    }
    if (!pcm || !frames) throw new AudioFailure("audioUnsupported");
    const tail = pcm.tail();
    if (tail.length) yield tail;
  } catch (reason) {
    signal.throwIfAborted();
    if (reason instanceof AudioFailure) throw reason;
    throw new AudioFailure("audioUnsupported");
  }
}
