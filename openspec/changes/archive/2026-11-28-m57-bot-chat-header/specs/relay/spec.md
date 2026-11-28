## ADDED Requirements

### Requirement: REL-60 The QR code of a bot's link
`GET /api/bots/{id}/qr` SHALL need a session (REL-12) and answer the QR code of `{Admin:SiteUrl}/@username` (no slash twice) as `image/svg+xml`, black on white, made on the server (rule 7). An unknown or deleted bot SHALL get 404 `bot_not_found`.

#### Scenario: A user asks
- **GIVEN** the bot `game_bot` and `Admin:SiteUrl` `https://dalanet.ir/`
- **WHEN** a signed-in user asks for its QR code
- **THEN** the answer is 200, `image/svg+xml`, an `<svg>` with a `viewBox`, for `https://dalanet.ir/@game_bot`

#### Scenario: No bot or no session
- **WHEN** the id is unknown, or there is no session
- **THEN** the answer is 404, or 401
