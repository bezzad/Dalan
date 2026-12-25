## ADDED Requirements

### Requirement: ADM-36 Showcase sites and games
Admin SHALL keep the sites and games of the public showcase, each with its texts in Persian and English, a picture and a place. `GET /api/public/showcase` SHALL need no session and give each kind in its order; `GET /api/public/showcase/{id}/picture` SHALL give the picture with its own type and at most five minutes of cache. Levelwise, Hubertus Pilates and Valorians SHALL be moved in once, with the same texts, pictures and order.

#### Scenario: The three entries after the move
- **WHEN** a visitor asks for the showcase of a new or updated server
- **THEN** the sites are Levelwise and Hubertus Pilates and the game is Valorians, in this order, with their pictures

#### Scenario: Removed for good
- **GIVEN** an admin removed Valorians
- **WHEN** the server starts again
- **THEN** Valorians is not in the list

### Requirement: ADM-37 Changing the sites and games
Under `/api/admin/showcase`, `POST /entries` SHALL add an entry at the end of its kind, `PUT /entries/{id}` change it (no picture keeps the present one, a new kind puts it at the end there), `POST /entries/{id}/move` with `{"up": true|false}` change places with its neighbour of that moment, and `DELETE /entries/{id}` remove it. Each SHALL answer with the fresh list and be in the audit log. An unknown id SHALL get 404 `showcase_not_found`.

#### Scenario: Add and edit
- **WHEN** an admin adds a site with its texts and picture, then changes its name with no picture
- **THEN** it is the last site on the public page at once, with the new name and the same picture
- **AND** the audit log has `showcase.add` and `showcase.edit`

#### Scenario: A stale page
- **GIVEN** two admins who see the same list
- **WHEN** one removes an entry and the other moves the entries around it
- **THEN** each remaining entry is in the list once, and moving the removed one gets 404

### Requirement: ADM-38 What a showcase entry may hold
An address SHALL be `https`, with a host name that has a dot and no user or password, once in the list (409 `showcase_exists`); the server SHALL never fetch it. A picture SHALL be a PNG, JPEG or WebP by its bytes, never SVG, within `Admin:ShowcasePictureMaxKb` and `Admin:ShowcasePictureMaxSide`. No text SHALL be empty; a name is at most `Admin:ShowcaseNameMaxLength`, every other text and the address `Admin:ShowcaseTextMaxLength` characters.

#### Scenario: Not a picture
- **WHEN** an admin sends an SVG, a text named .png, a picture over a limit or a header with no size
- **THEN** the answer is 400 `bad_picture` and nothing changes

#### Scenario: Not an https address
- **WHEN** the address is `http:`, `javascript:`, `data:`, has a user name or no host name with a dot
- **THEN** the answer is 400 `bad_site_address`

#### Scenario: A text over its limit
- **WHEN** a text is empty or longer than its limit
- **THEN** the answer is 400 `bad_showcase_text`

### Requirement: ADM-39 The admin's order of the showcase bots
`GET /api/admin/showcase/listed` SHALL give the sites and games, and every listed bot in the public order, suspended ones marked. `POST /api/admin/showcase/bots/{bot id}/move` with `{"up": true|false}` SHALL change places with the listed neighbour of that moment and write `showcase.move` to the audit log. Removing a bot is the refusal of ADM-13, so its builder sees `refused`.

#### Scenario: Move
- **GIVEN** listed bots A, B and C
- **WHEN** the admin moves C up twice
- **THEN** the public order is C, A, B, and one more up changes nothing

### Requirement: ADM-40 Adding the admin's own bot to the showcase
`POST /api/admin/showcase/bots` with a bot id, description and category SHALL list a bot at the end at once and write `showcase.add` to the audit log, only when the admin owns it and it is public, not suspended, not deleted and not listed; else 404 `bot_not_found`. `GET /api/admin/showcase/listed` SHALL name these bots. A bot of another builder enters only through ADM-13.

#### Scenario: Another builder's bot
- **WHEN** the admin adds a public bot of another user by its id
- **THEN** the answer is 404 `bot_not_found` and the bot is not listed

#### Scenario: Own bot
- **WHEN** the admin adds their own public bot
- **THEN** it is the last bot of the public list, with no request to approve

## MODIFIED Requirements

### Requirement: ADM-13 Showcase review
`GET /api/admin/showcase` SHALL list the `pending` entries, oldest change first, at most `Admin:PageSize`, each with the bot's id, username, name, owner id, `suspended`, description, category, `icon` and change time. `POST /api/admin/showcase/{bot id}` with `{"approve": true|false}` SHALL set the entry to `listed` or `refused` and record `showcase.approve` or `showcase.refuse` in the audit log. A newly approved bot SHALL go to the end of the list; a bot that was listed and only waited for the review of a change SHALL keep its place. A refused bot loses its place. A bot with no entry SHALL get 404 `showcase_not_found`.

#### Scenario: Approve
- **GIVEN** a pending entry for bot 5
- **WHEN** an admin approves it
- **THEN** bot 5 is the last bot of the public showcase and the audit log has `showcase.approve`

#### Scenario: Refuse
- **GIVEN** a pending entry for bot 5
- **WHEN** an admin refuses it
- **THEN** bot 5 is not in the public showcase, the builder's list shows `refused`, and the request is gone from the pending list

#### Scenario: Not an admin
- **WHEN** a user who is not an admin lists the pending entries
- **THEN** the answer is 403
