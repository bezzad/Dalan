## Why

Dictation runs on the device, but today an offline reload cannot open a bot chat. A downloaded model should remain useful without a connection.

## What Changes

- Reopen a visited bot chat to write or dictate a local draft.
- Use the verified speech pack and saved worker scripts offline.
- Explain when the speech files need an internet connection.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `client`: Offline chat drafts and live dictation.

## Impact

Client startup, bot chat, service worker, speech file loading, and browser tests.
