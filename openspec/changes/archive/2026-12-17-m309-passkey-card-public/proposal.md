# m309: the Passkey card on a public bot's page

## Why
The owner looked for "Login with Passkey" on a public bot's page and did not find it: the card showed only for a private
bot. Owner's decision (2026-12-17): show it on every bot's page; on a public bot locked, with one line that says to make
the bot private first. Once the bot is private, the card works at once (m307).

## What changes
- CLI-187 (modified): every bot's page has the card. On a public bot the switch is off and disabled, with the grey line
  "First make the bot private."

## Impact
- `client/src/botPasskey.ts` (`passkeyLock`), `client/src/builder.ts`, `client/src/i18n.ts`, `client/tests/botPasskey.test.ts`.
  No server change, no new style or component.
