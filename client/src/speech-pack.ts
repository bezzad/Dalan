// CLI-216. Release and browser use the same immutable identities. Limits come from /api/settings.
export interface SpeechFile { url: string; size: number; v: string }
export const revision = "8bdecc4d2bdd3eb53f3c7961372f8b102ea86dd0";
function file(name: string, size: number, v: string): SpeechFile {
  return { url: "/speech/" + name, size, v };
}
export const files = {
  plain: file("tinyasr.wasm", 885977, "feaf674f85b66ff80243397f3c10f103d5eef92ffae277490601ea45af2eb0e7"),
  relaxed: file("tinyasr-relaxed.wasm", 881201, "02f5b68c069a71596817992adfdfeb1657e979b39fdb9463c48ecbef7acf1e1d"),
  vad: file("silero_vad.onnx.gz", 1936861, "4f4fd094f7d05a852d037c5c190c91fd2c0b87047f4f788da63ad7322e7fbc13"),
  model: file("en-fa.tzf.gz", 30111631, "026ec5da9f9eede7619f2c18e1fe2766a389dd6368f998572d2edc7cb9e36411"),
};
