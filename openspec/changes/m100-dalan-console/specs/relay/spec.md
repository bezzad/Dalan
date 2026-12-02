## ADDED Requirements

### Requirement: A bot linked to a site (REL-65)
A builder MAY link a bot to one of their own sites (`PUT /api/builder/bots/{id}/site`, `{"site":"<name>"}`, or `null` to unlink); a site of another owner SHALL get 404 `site_not_found`. Many bots MAY link to one site. Unlinking, or making a linked bot public (REL-64, m101), SHALL send `console_off` (CON-13) on the site's tunnel at once. The link SHALL be shown only to the builder (CLI-153) and SHALL never reach other users or the bot's Bot API.

#### Scenario: Two bots, one PC
- **WHEN** the builder links `@workbot` and `@homebot` to the site `k3x9q2pc`
- **THEN** both links are saved and `GET /api/bots/{id}` of each, for the builder, names `k3x9q2pc`
