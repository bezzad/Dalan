# m306: Login with Passkey for a private bot

## Why
The owner wants a private bot (REL-64) that opens only with a passkey, not with a normal Dalan session (SMS, email or
password). Dalan's passkeys live on the sites domain (relying party `dalans.ir`, SITE-30), and the chat is on `dalanet.ir`,
so the browser cannot use them there. Owner's decision (2026-12-17): the check runs on the owner's own console site
(`<name>.dalans.ir`) with the passkeys the owner already has, and comes back to Dalan with a short one-time code. No new
passkey is made, and one check opens both the console and the bot.

## What changes
- REL-69 (new): a private bot's "Login with Passkey" switch, off for every bot (existing bots do not change). Only the
  owner turns it on or off, each time with a passkey check (a one-time code); turning it on gives one-time recovery
  codes. Making the bot public turns it off and needs the same check. Audited as `bot.passkey`.
- REL-70 (new): while it is on, the bot's chat, find, QR, files and live events open for the owner only after a passkey
  check in this browser (`Relay:BotPasskeyHours`); push notices have no text. The bot token, long polling and webhook do
  not change.
- REL-71 (new): a lost passkey: a recovery code turns the switch off, once.
- SITE-64 (new): the check on the owner's console site: `/.dalan/passkey/bot`, the site's passkey session (or a new
  passkey login), then a one-time code (short, bound to the owner and the bot) back to a fixed Dalan address.
- CLI-187 (new): the switch on the bot's page, the recovery codes once with Copy and Download, and "make a console site
  with a passkey first" when the owner has none.
- CLI-188 (new): a locked chat shows one card with "Confirm with passkey".

New settings: `Relay:BotPasskeyHours` (12), `Relay:BotRecoveryCodes` (10), `Sites:BotPasskeyCheckMinutes` (5),
`Sites:BotPasskeyCodeSeconds` (120). Turning on or off needs a check of at most `Sites:PasskeyFreshMinutes`.
