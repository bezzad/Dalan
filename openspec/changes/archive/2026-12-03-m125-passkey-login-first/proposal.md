# m125: Try the passkey first, in every browser

## Why
Owner (2026-12-03), after m124: on a Mac in Chrome the console site went to "Add a passkey for this device", Chrome's window
offered Google Password Manager, and the page then said "This password manager already has a passkey of yours". The browser
had the passkey; only the device mark (new in m124) was missing. A user must never see the add page when the browser can log in.

## What changes
- SITE-55 (modified): `/.dalan/passkey` is the login page in every browser and asks for the passkey at once. Only when no
  passkey is found (or it is cancelled) does a browser with no mark go on to Dalan's login; with the mark the page offers "Try again".
- SITE-54 (modified): the mark only decides what a failed try shows.
- SITE-56 (modified): on the add page, `InvalidStateError` (the password manager already has a passkey of the owner's) logs in
  with that passkey at once. No "I have a passkey on another device" button.
- SITE-42 (modified): its message stays only for a site not in mode passkey (a link from a bot or the terminal).
- The page's script moves to `Passkeys/passkey.js` (embedded, inlined with the nonce) so browser tests run the same file:
  `tests/client-e2e/passkey.spec.ts`, Chromium with a virtual authenticator.

## Decisions
- No new setting. The owner check stays on the server (SITE-41).
