## Context

CLI-215 through CLI-217 already load a verified bilingual TinyASR pack and keep a replaceable span in the composer. The chat rebuilds bubbles when messages arrive. The voice bar currently ends with Cancel or Send.

## Goals / Non-Goals

Keep one worker per chat and one selected language per run. Do not send audio for recognition, add a server job, detect languages or alter normal Send.

## Decisions

- Reserve the shared engine from the first press through flush. Disable other speech starts. Cancel releases the session and source, keeping a ready model warm. Reuse the existing language selection and caption writer.
- Add a third action on the recording bar. Stop into the attachment card and preserve the original voice type and seconds for explicit Send. Preserve both existing bar actions.
- Key player results by message inside the open chat so a redraw keeps text. Keep them out of message data and drafts.
- Use native browser decoding and mono chunks with one pending worker push. Read containers with Mediabunny (MPL-2.0, self-hosted, loaded on the first press) and decode with WebCodecs, which bounds memory on long inputs. Fall back to Web Audio for a codec found only there. Reject unsupported formats locally. A failed download is a different error, and offline it reuses the text of CLI-221.
- Add Relay settings SpeechFileMb (20 MiB, matching the initial upload limit) and SpeechFileSeconds (600 seconds). Keep the existing upload limit independent so users can still send a file without recognition.

## Risks / Trade-offs

Codec support varies. Measure all six formats and real FLEURS samples in both CI browsers. Reuse existing error and control styles. Long speech may reach caption limits. Leave visible text editable. A hidden page ends a run, as it does for live dictation. A send ends a caption's run but not a player's.

## Measured in CI

The real WASM with public FLEURS clips (English 6.5 s, Persian 9.5 s), 48 kHz stereo, on the shared GitHub runner. Time runs from the first piece to the last. Words were visible after 1.4 to 2.1 s of audio and the model loaded once in every case.

| Format | Codec | Clip | Chromium | WebKit |
|---|---|---|---|---|
| OGG | Vorbis | en | 3.8 s | 3.9 s |
| OPUS | Opus | en | 4.4 s | 3.7 s |
| MP3 | MP3 | en | 3.6 s | 3.7 s |
| WAV | PCM | fa | 7.1 s | 6.9 s |
| M4A | AAC | en | 3.8 s | 3.4 s |
| WEBM | Opus | en | 4.1 s | 3.9 s |

Feeding a 1.7 minute file through a stand-in recogniser held the page for 169 ms at most in Chromium and 62 ms in WebKit. Real phones and Safari on a device were not measured.

## Migration Plan

Ship with the site and existing speech switch. No data migration. Disable speech for rollback.
