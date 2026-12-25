## MODIFIED Requirements

### Requirement: REL-43 Public showcase
`GET /api/showcase` SHALL need no session and give `categories` and `bots`: only bots whose entry is `listed` and that are not suspended, in the admin's order (ADM-39; bots listed before it keep their order by id), at most `Relay:ShowcasePageSize` (start 50). `category=<key>` keeps one category; `after=<id>` gives the bots after that bot in the order. `GET /api/showcase/{id}/icon` SHALL need no session and give the icon of a listed, not suspended bot, else 404 `not_found`.

#### Scenario: Only listed bots
- **GIVEN** bot A is listed, bot B is pending, bot C was refused and bot D has no entry
- **WHEN** a visitor with no session asks for the showcase
- **THEN** only bot A is in the answer, with `id`, `username`, `name`, `description`, `category` and `icon` (true or false)

#### Scenario: Suspended bot
- **GIVEN** a listed bot that the admin suspends
- **WHEN** a visitor asks for the showcase and the bot's icon
- **THEN** the bot is not in the list and the icon gets 404

#### Scenario: One category, next page
- **GIVEN** `Relay:ShowcasePageSize` is 1 and two listed games and one listed tool
- **WHEN** a visitor asks with `category=games`, then with `after` the first answer's id
- **THEN** each answer has one game, and no tool

#### Scenario: Pages in the admin's order
- **GIVEN** `Relay:ShowcasePageSize` is 1 and the admin moved the newest of three listed bots to the top
- **WHEN** a visitor asks page by page with `after` the last bot's id
- **THEN** the newest bot is first and each bot comes once
