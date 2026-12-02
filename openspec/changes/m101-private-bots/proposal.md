# m101: a bot is public or private (console prerequisite 1.1)

## Why
The Dalan console (m100, decision 5) is allowed only for a private bot: one that nobody but its builder can find or
chat with. Today every bot is public (REL-13).

## What changes
- REL-64 (from m100, now with its test): `PUT /api/builder/bots/{id}/visibility` with `{"private": true}`. A private bot
  is found, started and written to only by its builder; others get `bot_not_found`. Making it private stops the other
  users' chats (like REL-58) and takes it out of the showcase; a private bot cannot ask for the showcase
  (409 `bot_private`). The change is in the audit log. The bot's JSON for its builder has `private`.
- The app manifest and icon of `/@<username>` (REL-54) stay public, so the builder can install the private bot as an app.
- The console cut (`console_off`) moves to REL-65 and CON-13, which have the link to a site.
- CLI-154: a "Private" switch on the bot's page (`/bots/<username>`), which asks first when it turns on.
- Data: `relay.bots.private` (boolean, false). No new setting.
