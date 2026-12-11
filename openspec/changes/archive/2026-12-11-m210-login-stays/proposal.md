# m210: a login from the landing page stays on the landing page

## Why
Owner (2026-12-11): on dalanet.ir, Safari and Chrome, "Log in" on the landing page (`/`, no `next` in the address)
sometimes ended on My bots, and sometimes inside a bot's chat or the console. Two causes:
- CLI-63 sent a login from `/` with no asked address to My bots (`/bots`).
- The address kept for a GitHub or Google round trip (`sessionStorage` `dalan.next`) had no end: a round trip left
  halfway (back from GitHub, an error, a second-factor stop) left it there, and a later login in the same tab went to
  that old chat or consent screen (the console's "Login with Dalan").

## What changes
- CLI-63 (changed): with no asked address, a login from `/` stays on `/`.
- CLI-186 (new): the kept address is for one round trip only: it ends after `next_seconds`, is taken once, and is
  cleared by a logout, by a login error that comes back, and by a finished login. Only an internal path is kept.
- AUTH-16 (changed): `/api/auth/settings` also gives `next_seconds`, the longer of `Identity:GitHub:StateSeconds` and
  `Identity:Google:StateSeconds` (no new setting: the kept address lives as long as the round trip may).
