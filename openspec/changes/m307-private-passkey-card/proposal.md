# m307: the Passkey switch works right after a bot is made private

## Why
On a bot's page, turning "Private" on kept only `private` and `showcase` from the server's answer. `passkey_site`
stayed empty (it is sent only for a private bot), so the new "Login with Passkey" card showed the switch disabled with
"First make a console site with a passkey." until the page was loaded again, even for an owner with a console site.

## What changes
- CLI-187 (modified): after Private changes, the page takes the whole bot from the server's answer (`passkey`,
  `passkey_site` too), so the Passkey card at once shows the right state.

## Impact
- `client/src/panels.ts` (`takeSaved`), `client/src/builder.ts`, `client/tests/panels.test.ts`. No server change.
