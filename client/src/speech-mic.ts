// CLI-217. The audio thread averages each sample's share of a 16 kHz interval, also at fractional rates.
declare const sampleRate: number;
declare class AudioWorkletProcessor { readonly port: MessagePort }
declare function registerProcessor(name: string, processor: typeof AudioWorkletProcessor): void;

registerProcessor("speech-mic", class extends AudioWorkletProcessor {
  private step = sampleRate / 16000;
  private left = this.step;
  private sum = 0;
  private piece = new Float32Array(640); // 40 ms
  private count = 0;

  process(inputs: Float32Array[][]) {
    for (const sample of inputs[0]?.[0] ?? []) {
      let part = 1;
      while (part >= this.left) {
        part -= this.left;
        this.piece[this.count++] = (this.sum + sample * this.left) / this.step;
        if (this.count === this.piece.length) {
          this.port.postMessage(this.piece, [this.piece.buffer]);
          this.piece = new Float32Array(640);
          this.count = 0;
        }
        this.sum = 0;
        this.left = this.step;
      }
      this.sum += sample * part;
      this.left -= part;
    }
    return true;
  }
});
export {};
