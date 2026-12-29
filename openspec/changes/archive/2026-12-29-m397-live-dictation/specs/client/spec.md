## ADDED Requirements

### Requirement: CLI-215 Dictate in a bot chat
The composer SHALL have a distinct, labelled dictation icon in both languages when enabled. Dictation SHALL show and refine words during speech, preserve typed edits, committed sentences, replies and drafts, scroll to the latest words and continue across pauses. Stop SHALL release capture and finalize the remaining words. Sending, leaving or hiding SHALL release capture and discard late results. Dictation SHALL never send a message.

#### Scenario: An editable draft
- **WHEN** a person dictates, types, pauses, continues and stops
- **THEN** the draft shows words before Stop, replaces partial words without repeats and keeps the edits

#### Scenario: End capture
- **WHEN** a person sends, leaves or hides the chat
- **THEN** the microphone stops and late results cannot change the box

#### Scenario: Voice remains separate
- **WHEN** the person chooses Record in an empty composer
- **THEN** the recording bar opens and Cancel discards the recording as before

### Requirement: CLI-216 Verified speech files
The site SHALL serve pinned speech files locally. The browser SHALL fetch them on first use with progress, keep them in IndexedDB where available and verify sizes and SHA-256 before use. Only the speech worker response SHALL permit WebAssembly compilation. The admin SHALL control availability and limits.

#### Scenario: Prepare again
- **WHEN** a new worker loads a previously checked pack with one damaged file
- **THEN** only that file needs another download

#### Scenario: Policy
- **WHEN** the page and worker scripts are served
- **THEN** only the speech worker has wasm-unsafe-eval

### Requirement: CLI-217 Local streaming in Persian and English
The client SHALL capture small mono chunks in an AudioWorklet and stream them to a reusable TinyASR worker in one selected language per session. It SHALL keep audio local, bound stalled work, and use no alternative recogniser.

#### Scenario: Both languages
- **WHEN** real Persian and English speech is streamed in the matching sessions
- **THEN** each yields live words and a final transcript, and repeated audio runs faster than real time

#### Scenario: Stalled preparation
- **WHEN** preparation stalls beyond the configured interval
- **THEN** the user can retry and the microphone is free
