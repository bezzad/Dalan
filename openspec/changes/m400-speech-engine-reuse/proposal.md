## Why

The speech engine is closed on every chat change and when the tab is hidden, so the next dictation waits for it to load again. The owner wants it loaded once and reused.

## What Changes

- One speech engine per page, shared by dictation and file transcription.
- A chat change or a hidden tab stops the microphone and the file job, and keeps the engine.
- A long idle time or a logout ends the worker. The idle time is an admin setting.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `client`: the speech engine is reused.

## Impact

Client speech code, one client setting (`Relay:SpeechIdleSeconds`) and browser tests.
