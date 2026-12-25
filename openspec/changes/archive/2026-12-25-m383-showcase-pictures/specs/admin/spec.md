## ADDED Requirements

### Requirement: ADM-41 A showcase picture for each language
A site or game SHALL have one picture for both languages, or one for Persian and one for English. In both lists each language SHALL hold the address of its picture, else of the other one; `pictures` SHALL name the present ones (`both`, or `fa` and `en`). A change SHALL send in `pictures` new bytes (`data`, ADM-38) or a present one (`keep`) for each one it wants; one it does not name is gone. No picture at all SHALL get 400 `bad_picture`.

#### Scenario: Two pictures
- **WHEN** an admin saves a Persian and an English picture
- **THEN** the Persian texts have the address of the first and the English texts that of the second

#### Scenario: One is missing
- **WHEN** an admin saves only an English picture for "each language"
- **THEN** both languages have the address of the English picture, and `pictures` is `en`

#### Scenario: Back to one
- **GIVEN** an entry with two pictures
- **WHEN** the admin saves `both` with `keep` of the English one
- **THEN** both languages show it and the Persian one is gone

#### Scenario: The entries that were there
- **GIVEN** Levelwise and Valorians with the picture they came with
- **WHEN** the server is updated
- **THEN** they have an English picture beside the Persian one, and Hubertus Pilates keeps one for both
- **AND** an entry whose picture the admin changed, or that was removed, stays as it is

### Requirement: ADM-42 The admin's picture of a showcase bot
`PUT /api/admin/showcase/bots/{bot id}/pictures` SHALL set the showcase picture of a listed bot like ADM-41, within the limits of ADM-38, with a picture text in Persian and in English, and write `showcase.edit` to the audit log. An empty `pictures` SHALL take it away, so the bot's icon shows again. It SHALL never change the bot's own icon. A bot that is not listed SHALL get 404 `showcase_not_found`.

#### Scenario: Set and take away
- **WHEN** the admin sets a picture for a listed bot, then sends none
- **THEN** the public list has the picture in both languages, then none, and the bot's icon is the same all the time

#### Scenario: Refused input
- **WHEN** the picture is an SVG or over a limit, or a picture has no text
- **THEN** the answer is 400 `bad_picture` or `bad_showcase_text` and nothing changes

## MODIFIED Requirements

### Requirement: ADM-36 Showcase sites and games
Admin SHALL keep the sites and games of the public showcase, each with its texts in Persian and English, its pictures (ADM-41) and a place. `GET /api/public/showcase` SHALL need no session and give each kind in its order; `GET /api/public/showcase/{id}/picture` SHALL give a picture with its own type and at most five minutes of cache. Levelwise, Hubertus Pilates and Valorians SHALL be moved in once, with the same texts, Persian pictures and order.

#### Scenario: The three entries after the move
- **WHEN** a visitor asks for the showcase of a new or updated server
- **THEN** the sites are Levelwise and Hubertus Pilates and the game is Valorians, in this order, with their pictures

#### Scenario: Removed for good
- **GIVEN** an admin removed Valorians
- **WHEN** the server starts again
- **THEN** Valorians is not in the list

### Requirement: ADM-37 Changing the sites and games
Under `/api/admin/showcase`, `POST /entries` SHALL add an entry at the end of its kind, `PUT /entries/{id}` change it (no `pictures` keeps the present ones, a new kind puts it at the end there), `POST /entries/{id}/move` with `{"up": true|false}` change places with its neighbour of that moment, and `DELETE /entries/{id}` remove it. Each SHALL answer with the fresh list and be in the audit log. An unknown id SHALL get 404 `showcase_not_found`.

#### Scenario: Add and edit
- **WHEN** an admin adds a site with its texts and picture, then changes its name with no picture
- **THEN** it is the last site on the public page at once, with the new name and the same picture
- **AND** the audit log has `showcase.add` and `showcase.edit`

#### Scenario: A stale page
- **GIVEN** two admins who see the same list
- **WHEN** one removes an entry and the other moves the entries around it
- **THEN** each remaining entry is in the list once, and moving the removed one gets 404
