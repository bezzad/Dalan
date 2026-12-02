# m102: link a bot to a site of the same builder (console prerequisite 1.2)

## Why
The Dalan console (m100) lives on one site per PC, and the owner opens it from the chat of a private bot (CLI-153). So a
bot needs to know its site. All bots of one PC link to the same site (decision 3).

## What changes
- REL-65 (from m100, now with its test): `PUT /api/builder/bots/{id}/site` with `{"site": "<name>"}` or
  `{"site": null}`. Only a site of the bot's builder; else 404 `site_not_found`. Many bots may link one site. The bot's
  builder JSON has `site`, only while that site is still the builder's (a deleted name taken by someone else is never
  shown). Audited as `bot.site`. Never shown to other users or the Bot API.
- `console_off` on unlink or on public (was in REL-65) moves to CON-13, built with the console itself, since no agent
  understands it yet.
- CLI-155: a "Linked app" choice on the bot's page: none, or one of the builder's sites.
- Relay asks Sites through `ISiteDirectory` (a contract, ARC-02). Data: `relay.bots.site` (text, null). No new setting.
