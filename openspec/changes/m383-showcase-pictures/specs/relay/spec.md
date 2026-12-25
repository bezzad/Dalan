## ADDED Requirements

### Requirement: REL-73 Showcase picture of a bot
Each bot of `GET /api/showcase` that has a showcase picture (ADM-42) SHALL have `fa` and `en`, each with the address and the text of the picture to show in that language: its own, else the other one; without a picture both are null. `GET /api/showcase/{id}/picture` SHALL need no session and give that picture of a listed, not suspended bot with its own type and at most five minutes of cache, else 404 `not_found`. The picture SHALL go when the builder takes the bot out of the showcase.

#### Scenario: One language only
- **GIVEN** a listed bot with only a Persian showcase picture
- **WHEN** a visitor asks for the showcase
- **THEN** `fa` and `en` have the address of that picture, each with the text of its language

#### Scenario: Suspended bot
- **GIVEN** a listed bot with a showcase picture that the admin suspends
- **WHEN** a visitor asks for the picture
- **THEN** the answer is 404 `not_found`
