## MODIFIED Requirements

### Requirement: REL-72 The check, and a public bot
`POST /api/bots/{id}/passkey/check` with `{"for": "chat" | "settings"}`, by the owner with a session, SHALL answer
`{"url"}` (SITE-64), or 409 `no_passkey_site`. The builder JSON (REL-45) SHALL have `passkey` and `passkey_site` (the
owner's site where the check runs, or null). Making the bot public while the switch is on SHALL need a code or recovery
code in the same body (else 403 `passkey_required`) and SHALL turn the switch off.
A successful settings check SHALL return directly to `/dashboard/bots/<username>` with the one-time code in the
fragment (SITE-65). A chat check SHALL still return to `/@<username>`.

#### Scenario: Public turns it off
- **GIVEN** a bot with the switch on
- **WHEN** the owner makes it public without a code, then with a code
- **THEN** the first is refused; the second makes it public with the switch off, audited

#### Scenario: Return to the dashboard and save
- **GIVEN** the owner starts a settings check for a private bot
- **WHEN** the console accepts the fresh passkey
- **THEN** the return address opens that bot's dashboard page directly
- **AND** after the owner enables the switch with that code, the builder list reports `passkey` true
