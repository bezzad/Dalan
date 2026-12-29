// CLI-217, CLI-220. Average each sample's share of a 16 kHz interval, also at fractional rates.
// Retain the fractional sample and unfinished 40 ms packet across decoder or worklet callbacks.
export class SpeechPcm {
  private step: number;
  private left: number;
  private sum = 0;
  private piece = new Float32Array(640);
  private count = 0;

  constructor(sampleRate: number) {
    this.step = this.left = sampleRate / 16000;
  }

  *packets(channels: Float32Array[]) {
    const first = channels[0];
    if (!first) return;
    for (let i = 0; i < first.length; i++) {
      let sample = first[i]!;
      for (let c = 1; c < channels.length; c++) sample += channels[c]![i]!;
      sample /= channels.length;
      let part = 1;
      while (part >= this.left) {
        part -= this.left;
        this.piece[this.count++] = (this.sum + sample * this.left) / this.step;
        if (this.count === this.piece.length) {
          yield this.piece;
          this.piece = new Float32Array(640);
          this.count = 0;
        }
        this.sum = 0;
        this.left = this.step;
      }
      this.sum += sample * part;
      this.left -= part;
    }
  }

  tail() { return this.piece.slice(0, this.count); }
}
