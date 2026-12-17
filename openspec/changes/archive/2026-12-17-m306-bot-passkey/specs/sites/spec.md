## ADDED Requirements

### Requirement: SITE-64 Where a bot's passkey check runs
For REL-72 the check SHALL run on the bot's linked site (REL-65) when it is the owner's and in mode passkey, else on the
owner's first site in mode passkey, only when the owner has a passkey. The start SHALL give
`https://<site>.<sites domain>/.dalan/passkey/bot#<token>` (256 random bits, kept hashed, live
`Sites:BotPasskeyCheckMinutes`, once). The session the check uses or makes SHALL stay, so one check opens both the
console and the bot.

#### Scenario: One check for the console and the bot
- **GIVEN** the owner logged in with a passkey on their console site
- **WHEN** the owner opens the bot's check link there
- **THEN** no new passkey prompt shows, and the page goes back to Dalan with a code

### Requirement: SITE-65 The one-time code back to Dalan
The page SHALL post its token to `/.dalan/passkey/bot`. With no passkey session (SITE-32) it SHALL answer 401 and the
page SHALL log in and come back; a settings check needs a session of at most `Sites:PasskeyFreshMinutes`. Then it SHALL
answer `{"url"}`: `Admin:SiteUrl`, a path with one leading "/" and `#passkey=<code>`: 256 random bits, kept hashed, live
`Sites:BotPasskeyCodeSeconds`, used once, only by the same owner for the same bot.

#### Scenario: The code is only for its owner and bot, once
- **GIVEN** a code made for bot A of owner X
- **WHEN** another user, or X for bot B, or X for A after its time or a second time, sends it
- **THEN** each is refused: 403 `passkey_required`, or 404 for a user to whom the private bot does not exist

#### Scenario: No open redirect
- **GIVEN** a check whose return path is "//evil.example"
- **WHEN** the page posts its token
- **THEN** it is refused, and no address outside Dalan is given
