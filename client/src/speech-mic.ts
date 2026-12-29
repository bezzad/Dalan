// CLI-217. The worklet and file reader share the same 16 kHz mono packet format.
import { SpeechPcm } from "./speech-pcm.ts";

declare const sampleRate: number;
declare class AudioWorkletProcessor { readonly port: MessagePort }
declare function registerProcessor(name: string, processor: typeof AudioWorkletProcessor): void;

registerProcessor("speech-mic", class extends AudioWorkletProcessor {
  private pcm = new SpeechPcm(sampleRate);

  process(inputs: Float32Array[][]) {
    for (const piece of this.pcm.packets(inputs[0] ?? [])) this.port.postMessage(piece, [piece.buffer]);
    return true;
  }
});
