## ADDED Requirements

### Requirement: A bot is public or private (REL-64)
A bot SHALL be `public` (start) or `private`, set by its builder (`PUT /api/bots/{id}/visibility`). A private bot SHALL be found (REL-13), started and chatted with only by its builder; anyone else SHALL get "bot not found". A private bot SHALL never be in the showcase. A change SHALL be in the audit log; a change to `public` SHALL send `console_off` (CON-13) at once.

#### Scenario: A stranger and a private bot
- **GIVEN** `@mypcbot` is private
- **WHEN** another user looks for `@mypcbot` or opens its link
- **THEN** they get "bot not found"

#### Scenario: Made public
- **WHEN** the builder makes a private bot public
- **THEN** the agent of its linked site gets `console_off` within a second

### Requirement: A bot linked to a site (REL-65)
A builder MAY link a bot to one of their own sites (`PUT /api/bots/{id}/site`, `{"site":"<name>"}`, or `null` to unlink); a site of another owner SHALL get 404 `site_not_found`. Many bots MAY link to one site. The link SHALL be shown only to the builder (CLI-153) and SHALL never reach other users or the bot's Bot API.

#### Scenario: Two bots, one PC
- **WHEN** the builder links `@workbot` and `@homebot` to the site `k3x9q2pc`
- **THEN** both links are saved and `GET /api/bots/{id}` of each, for the builder, names `k3x9q2pc`
