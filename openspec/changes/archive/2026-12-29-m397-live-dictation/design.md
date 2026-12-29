## Context

The chat already sends voice messages. TinyASR v10 requires one language per session, even with its bilingual model. Use the interface language initially and allow a long press to change it. Never guess with tinylid or call a speech service.

## Goals / Non-Goals

Show editable words during speech. Preserve Enter, replies and voice messages. Expose a reusable streaming API. File selection and automatic language detection are outside this change.

## Decisions

- Pin TinyASR at 8bdecc4d2bdd3eb53f3c7961372f8b102ea86dd0. Compared with the console pin, only Cargo metadata, the README and the app store exception change. Include GPL, exception, Silero MIT and source directions.
- Fetch at publish time into a verified build cache. Embed the files under /speech/ so runtime needs only the site. Keep immutable byte counts and hashes together. Admin settings under Relay are SpeechEnabled (true), SpeechPackMb (40 MiB), SpeechLoadSeconds (90 seconds without progress), SpeechWaitSeconds (10 seconds without a response).
- Use a dedicated worker to fetch on demand, validate even cached files and unpack straight into WASM memory. Bypass the shell cache to keep one IndexedDB copy. Only its response permits compilation. Release capture when the page leaves.
- Average input into 640-sample pieces at 16 kHz. Keep one model, a session per press and an id for late events. Append commits and replace the partial span. Track word times to protect edits inside that span. Use the existing textarea and its input event.
- Measure both models on public FLEURS speech and a joined bilingual clip in CI. Compare word error rates and measure the first partial, processing speed and queue delay over repeated speech before choosing the shipped model.

## Measurements and model choice

[Chromium CI run 52477336816](https://github.com/bezzad/Dalan/actions/runs/52477336816), commit 46dbe8ba. These are small sanity checks. The two public FLEURS dev clips are 9.54 s of Persian and 6.54 s of English. The mixed case joins them in that order with 0.5 s of silence. The test removes punctuation and ZWNJ and folds case before computing word error rate (lower is better).

| Model | Persian | English | Mixed | First partial in Persian / English |
| --- | ---: | ---: | ---: | --- |
| fa, session fa | 7.7% | 33.3% | 21.4% | 1.36 / 1.40 s |
| en-fa, matching session | 7.7% | 6.7% | 57.1% with either language | 1.36 / 2.04 s |

Ship en-fa. It supports both requested session codes, ties on Persian, improves English and saves 5,704,069 bytes per first download. The fa model only accepts fa, so its English test uses fa. Its mixed score was better. For a language change, stop and select the other language. This is not automatic code switching.

First partial is the amount of audio fed before a live result. The test also times every push through the browser worker. For 16 consecutive English clips in one session (104.64 s), each 6.54 s took 2.76–3.59 s to process at full speed. The worst round trip was 395 ms. With packets arriving every 40 ms, carrying excess work forward, peak estimated queue plus processing delay was 321 ms on the first clip, 395 ms overall and 367 ms on the last. This measures the CI browser, not microphone or phone latency.

## Risks / Trade-offs

Mobile memory or processing speed can limit dictation. Bound work and leave the visible draft on failure. Mixing languages in one turn may reduce accuracy. The app store exception leaves source and licence duties in place.

## Release verification

[Final CI](https://github.com/bezzad/Dalan/actions/runs/52480175682) reproduced the error rates above. Peak estimated delay in the long test was 351 ms on the first clip, 384 ms overall and 361 ms on the last. [UI evidence](https://github.com/bezzad/Dalan/actions/runs/52480175659) compares 6ff02138 with 816971b1.

Site v1.454.0 served both WASM builds, Silero and en-fa from its own origin with the pinned sizes and SHA-256 values. The observed speech-worker.js SHA-256 was 39eacf207fa9b3a6e516f88fb9c6a3cc8865bd1f97a0a71ee87adccaf21138cb. The worker response allowed WASM and the page policy did not. No physical phone measurement.
