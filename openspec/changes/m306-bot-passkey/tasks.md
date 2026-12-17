## 1. Server
- [x] 1.1 Relay: `relay.bots.passkey` (false for every bot), `relay.bot_recovery_codes`; on, off, recovery codes, audit `bot.passkey` (REL-69, REL-71)
- [x] 1.2 Relay: the lock on find, chat, files, QR, events and push; the browser's check cookie (REL-70)
- [x] 1.3 Sites: `sites.bot_passkey_checks`, `/.dalan/passkey/bot`, the one-time code; contract `IBotPasskeyChecks` (SITE-64)
- [x] 1.4 Tests: BotPasskeyTests (existing bot unchanged, lock, code once, user and bot bound, no open redirect, recovery, visibility)

## 2. Client
- [x] 2.1 Bot page: "Login with Passkey" switch, recovery codes, no console site note (CLI-187)
- [x] 2.2 Chat: the locked card and the code coming back (CLI-188)
- [x] 2.3 Tests, i18n (fa, en), docs/PAGES.md
