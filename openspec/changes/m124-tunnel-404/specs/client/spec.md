## RENAMED Requirements

- FROM: `### Requirement: CLI-40 Closed gate for an unknown address`
- TO: `### Requirement: CLI-40 Tunnel for an unknown address`

## MODIFIED Requirements

### Requirement: CLI-40 Tunnel for an unknown address
An address the site does not know SHALL show a "not found" page instead of the landing page: the site header, the owner-approved WebP of a tunnel of Dalan arches with 404 at its end, one short sentence and a button to the home page. The same local image SHALL be used in both languages and themes (rule 7); its accessible text SHALL be ۴۰۴ in Persian and 404 in English. The artwork and its dark green background SHALL keep the approved colours, without changing the app theme or header. The glow SHALL stop animating when reduced motion is requested.

#### Scenario: Unknown address
- **WHEN** a visitor or a logged-in user opens `/no-such-page`
- **THEN** the page is "not found", with the tunnel and a button to `/`

## ADDED Requirements

### Requirement: CLI-173 An unknown bot name is the not-found page
When `/@name` has no bot (`bot_not_found`), the screen SHALL show the same not-found page as CLI-40, with its title, the sentence "No bot with this name was found." and the button to the home page, under the chat header. It SHALL NOT show an empty chat with an error line.

#### Scenario: No such bot
- **WHEN** a user opens `/@mofid` and no bot has that name
- **THEN** the screen shows the tunnel, the bot sentence and a button to `/`, and no message box
