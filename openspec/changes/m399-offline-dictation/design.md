## Context

The service worker caches the app shell and skips API responses. A signed-in chat still requires live calls at startup. The TinyASR worker keeps verified binaries in IndexedDB.

## Decisions

Keep the shell ready from the first visit. Use saved speech scripts and recheck binary sizes and hashes offline. Keep only the local keys and composer settings needed to reopen an online-visited chat for drafting. Restore the regular chat after revalidation. Keep messages, credentials, and send actions out of offline storage. Clear the offline chat record on logout or a known expired session.

## Risks

The browser can evict offline files. A user can still type a draft when the speech pack is missing. An offline composer cannot check for server changes until reconnecting.

## Configuration

Reuse the existing speech and composer limits. There are no new settings.
