## Context

CLI-215 through CLI-217 already load a verified bilingual TinyASR pack and keep a replaceable span in the composer. The chat rebuilds bubbles when messages arrive. The voice bar currently ends with Cancel or Send.

## Goals / Non-Goals

Keep one worker per chat and one selected language per run. Do not send audio for recognition, add a server job, detect languages or alter normal Send.

## Decisions

- Reserve the shared engine from the first press through flush. Disable other speech starts. Cancel releases the session and source, keeping a ready model warm. Reuse the existing language selection and caption writer.
- Add a third action on the recording bar. Stop into the attachment card and preserve the original voice type and seconds for explicit Send. Preserve both existing bar actions.
- Key player results by message inside the open chat so a redraw keeps text. Keep them out of message data and drafts.
- Use native browser decoding and mono chunks with one pending worker push. Read containers with Mediabunny (MPL-2.0, self-hosted, loaded on the first press) and decode with WebCodecs, which bounds memory on long inputs. Fall back to Web Audio for a codec found only there. Reject unsupported formats locally.
- Add Relay settings SpeechFileMb (20 MiB, matching the initial upload limit) and SpeechFileSeconds (600 seconds). Keep the existing upload limit independent so users can still send a file without recognition.

## Risks / Trade-offs

Codec support varies. Measure all six formats and real FLEURS samples in both CI browsers. Reuse existing error and control styles. Long speech may reach caption limits. Leave visible text editable. A hidden page ends a run, as it does for live dictation. A send ends a caption's run but not a player's.

## Migration Plan

Ship with the site and existing speech switch. No data migration. Disable speech for rollback.
