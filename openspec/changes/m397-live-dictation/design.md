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

## Risks / Trade-offs

Mobile memory or processing speed can limit dictation. Bound work and leave the visible draft on failure. Mixing languages in one turn may reduce accuracy. The app store exception leaves source and licence duties in place.
