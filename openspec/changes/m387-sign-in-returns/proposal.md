## Why

Owner, 2026-12-25: the console's sign-in is too short, and when it ends the page does not go to the passkey login by itself: no command works until the app is closed and opened again.

The page asks the gate only by accident (a poll that is redirected). It then loads itself again, again and again, each time cancelling the load before it; what it was sending, the typed text and the open chat are lost; with a file in the box it does not go at all.

## What Changes

- A passkey login lasts 24 hours by default, not 12 (SITE-32). It stays a setting, counted from the passkey check.
- Every call of the console's page meets the end of the sign-in in one way: the page asks its own address once, and only the gate's redirect to the passkey page counts. Then it goes there, once, and comes back (CON-474).
- The chat, the typed text, a message that was on its way and the files in the box survive the trip (CON-475, CON-466).
- When only the console's own cookie is over, the page renews it without a reload (CON-474).

## Capabilities

### New Capabilities

### Modified Capabilities

- `sites`: SITE-32.
- `console`: CON-466, CON-474, CON-475.

## Impact

`Sites:PasskeyLoginHours`, the console's page (`net.js`, `chat.js`, `app.js`), tests and docs. The gate, its 401 and `X-Dalan-Auth-Time` do not change. No new setting and no new text. A sign-in made before the change keeps its 12 hours.
