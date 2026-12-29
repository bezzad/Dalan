## Context

The service worker caches the app shell and skips API responses. A signed-in chat still requires live calls at startup. The TinyASR worker keeps verified binaries in IndexedDB.

## Decisions

Keep the shell ready from the first visit. Use saved speech scripts and recheck binary sizes and hashes offline. Keep only the local keys and composer settings needed to reopen an online-visited chat for drafting. Restore the regular chat after revalidation. Keep messages, credentials, and send actions out of offline storage. Clear the offline chat record on logout or a known expired session.

## Risks

The browser can evict offline files. A user can still type a draft when the speech pack is missing. An offline composer cannot check for server changes until reconnecting.

## Configuration

Reuse the existing speech and composer limits. There are no new settings.

## Verification

[Browser CI](https://github.com/bezzad/Dalan/actions/runs/52499739138) passed both cases in Chromium and WebKit at 320px. A public English clip drove the real worklet and TinyASR after an offline reload. Live words appeared before Stop. The installed start URL restored the draft and reconnecting sent nothing. The Persian case covered missing files. The test simulated standalone mode and microphone input.

Site v1.455.0 served localDraft.js. Its service worker (build 1ff198ab444cac10) included the draft module, speech worker and worklet in the shell. The deployed speech worker reads IndexedDB, checks SHA-256 and stops before downloading missing files offline.
