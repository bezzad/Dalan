## ADDED Requirements

### Requirement: REL-65 A bot linked to a site
A bot's builder (or an admin) MAY link it to one of the builder's sites with `PUT /api/builder/bots/{id}/site` and `{"site": "<name>"}`, or unlink it with `{"site": null}`; another site or no site SHALL get 404 `site_not_found`, another body 400 `bad_request`. Many bots MAY link to one site. The builder JSON (REL-45) SHALL have `site` only while that site is still the builder's. Changes are audited (`bot.site`); other users and the Bot API never see the link.

#### Scenario: Two bots, one PC
- **GIVEN** the builder owns the site `homepc`
- **WHEN** they link `workbot` and `homebot` to `homepc`
- **THEN** the builder JSON of each has `site` "homepc"

#### Scenario: Another builder's site
- **WHEN** the builder links a bot to a site of another user, or to a name with no site
- **THEN** the answer is 404 `site_not_found` and nothing changes

#### Scenario: Unlink
- **GIVEN** a bot linked to `homepc`
- **WHEN** the builder sends `{"site": null}`
- **THEN** its `site` is null

#### Scenario: The site is gone
- **GIVEN** a bot linked to `homepc`
- **WHEN** the builder deletes `homepc`
- **THEN** the bot's `site` is null
