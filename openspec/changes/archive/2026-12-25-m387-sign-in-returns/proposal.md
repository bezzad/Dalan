## Why

Owner, 2026-12-25: the console's sign-in is too short, and when it ends the page does not go to the passkey login by itself: no command works until the app is closed and opened again.

The tests with a gate that ends the session show, in Chromium and in WebKit: with a photo or file in the message box the page never goes to the login (CON-466 kept it there, with a button for a new tab, which an installed iPhone app does not share its sign-in with), so everything the owner sends is refused. With an empty box it does go, but only by loading itself again: the open chat, the typed text and the message on its way are lost. Requests left hanging when a phone sleeps could not be tried on a real iPhone.

## What Changes

- A passkey login lasts 24 hours by default, not 12 (SITE-32). It stays a setting, counted from the passkey check.
- Every call of the console's page meets the end of the sign-in in one way: the page asks its own address once, and only the gate's redirect to the passkey page counts. Then it goes there, once, and comes back (CON-474).
- The chat, the typed text, a message that was on its way and the files in the box survive the trip (CON-475, CON-466).
- When only the console's own cookie is over, the page renews it without a reload (CON-476).

## Capabilities

### New Capabilities

### Modified Capabilities

- `sites`: SITE-32.
- `console`: CON-466, CON-474, CON-475, CON-476.

## Impact

`Sites:PasskeyLoginHours`, the console's page (`net.js`, `chat.js`, `app.js`), tests and docs. The gate, its 401 and `X-Dalan-Auth-Time` do not change. No new setting and no new text. A sign-in made before the change keeps its 12 hours.
