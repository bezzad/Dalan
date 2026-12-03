# m122: console guide knows your console; the waiting box stops spinning for a bot that works

## Why
The owner (2026-12-03): (1) the console guide walks a user through setup even when they already have a console;
(2) on the bot guide, picking a bot that is already online leaves "waiting" turning for ever; (3) the guide suggested
`<username>pc` ("Bezzad PC"), which puts the user's own name into a console name; the console should be named by
what it is: console, shell, terminal.

## What changes
- CLI-163 (new): the waiting box also works when it is not on the page yet (a step shown only once a bot is chosen).
  The old box stopped asking after 3 seconds if it was hidden then, so a bot chosen later never got its tick.
- CLI-164 (new): the console guide suggests `console`, `shell` or `terminal` (then `console2`, `console3`…), the first
  that is free for this user, never a name made from their name or account. A user who already has a console site sees it
  at the top with Open console; running the command again on the same computer keeps it.
- SITE-53 (new): `GET /api/sites/free?names=a,b,c` says which of the names this user could take.
- CLI-162 scenario "Ready command" changes: the name is the free suggestion, not `<name>pc`.
- New setting `Sites:MaxFreeNameChecks` (20): names asked about at once.
- A "console site" is a site of the user with login mode `passkey` (what `dalan console setup` makes, CON-28); no new
  stored flag. The guide has no tie to bots except the shared waiting box.
