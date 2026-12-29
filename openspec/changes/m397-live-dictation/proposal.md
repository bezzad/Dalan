## Why

People want to speak a draft in a bot chat and correct it as words appear. Sending a voice message serves a different purpose.

## What Changes

- Add a separate control for live Persian or English dictation in the existing composer.
- Keep audio on the device. Load verified TinyASR files on demand from Dalan.
- Keep voice recording, editing, replies, drafts and explicit sending.

## Capabilities

### Modified Capabilities

- `client` gains CLI-215 through CLI-217 for dictation, speech files and streaming.

## Impact

Client, host settings and worker policy, release packaging, licences and browser tests. No change to the agent or bot API.
